// ─────────────────────────────────────────────────────────────────────────────
// CleverSys — Global Barcode Scanner Interceptor (HID / keyboard-wedge)
//
// A hardware barcode gun behaves as a keyboard: it emits the whole code as a
// burst of `keydown` events a few milliseconds apart, then a terminator
// (Enter or Tab). Humans type far slower and with jitter, so cadence is the
// discriminator.
//
// DESIGN RULE — manual typing is sacred:
//   The interceptor is completely *silent* until a burst is proven to be a
//   scanner. It never calls preventDefault(), never buffers into a global
//   sink, and never edits a field for the first key(s) of a burst. Only after
//   `minLength` consecutive keystrokes arrive faster than `maxInterKeyDelayMs`
//   does it "arm", and only then does it start suppressing keys and reclaiming
//   whatever already leaked into the focused field.
//
// The listener runs in the CAPTURE phase on `window`, so it sees keys before
// element handlers and before Blazor's delegated handlers — which is what lets
// it suppress a confirmed scanner burst without the field ever receiving it.
//
// Nothing here blocks: the handler is synchronous and O(1) per key; the only
// async work is a fire-and-forget interop hop.
// ─────────────────────────────────────────────────────────────────────────────

const DEFAULTS = {
  // Max gap (ms) between two keys to still count as one scanner burst.
  // Deliberately tight so ordinary fast typing can never be mistaken for a gun.
  maxInterKeyDelayMs: 40,
  // If no terminator arrives this long after the last key, the burst is stale.
  terminatorTimeoutMs: 350,
  // Consecutive fast keys required before a burst is treated as a scan. This is
  // the main guard against false positives: a human cannot sustain 5 sub-40ms
  // keystrokes by accident. Lower it for short PLU barcodes (3–4 digits).
  minLength: 5,
  // Longest buffer we will accumulate (memory / runaway protection).
  maxLength: 128,
  // Characters most scanners are configured to emit after the code.
  terminators: ['Enter', 'Tab'],
  // The dedicated barcode input. While it holds focus this module does nothing:
  // the page owns that field (visible typing + Enter submit).
  targetSelector: '[data-barcode-target]',
  // While any of these is visible the listener stays completely out of the way
  // (modal dialogs, confirmation prompts, destructive flows…).
  blockSelectors: ['.modal-backdrop', '[role="dialog"]', '[data-scan-block="true"]'],
  // Opt-out hook: focus inside any element carrying this attribute (or a
  // descendant of one) disables capture entirely — e.g. data-ignore-barcode="true".
  ignoreAttribute: 'data-ignore-barcode',
  // Put focus back in the target input after a completed scan.
  autoRefocus: true,
};

let cfg = { ...DEFAULTS };
let dotNetRef = null;
let enabled = true;
let started = false;

// ── burst state machine ─────────────────────────────────────────────────────
// phase: 'idle'      → nothing happening
//        'candidate' → a few fast keys seen; STILL fully passing through
//        'confirmed' → proven scanner; keys now suppressed
let phase = 'idle';
let buffer = '';
let firstKeyAt = 0;
let lastKeyAt = 0;
let resetTimer = 0;
// Text that was allowed to reach the focused field before the burst armed.
// Removed in one go only when the scan is confirmed.
let leakTarget = null;
let leakText = '';

const NON_TEXT_INPUT_TYPES = new Set([
  'checkbox', 'radio', 'button', 'submit', 'reset', 'file', 'range',
  'color', 'image', 'date', 'time', 'month', 'week', 'datetime-local',
]);

function isEditable(el) {
  if (!el || typeof el.tagName !== 'string') return false;
  if (el.tagName === 'TEXTAREA') return true;
  if (el.tagName === 'INPUT') {
    const type = (el.getAttribute('type') || 'text').toLowerCase();
    return !NON_TEXT_INPUT_TYPES.has(type);
  }
  return el.isContentEditable === true;
}

function isVisible(el) {
  if (!el || typeof el.getClientRects !== 'function') return false;
  return el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
}

/** True while a modal/confirmation surface is on screen. */
function isBlocked() {
  for (const selector of cfg.blockSelectors) {
    try {
      if ([...document.querySelectorAll(selector)].some(isVisible)) return true;
    } catch {
      // A malformed selector must never take the listener down.
    }
  }
  return false;
}

/** True when the element (or any ancestor) opts out of barcode capture. */
function isIgnored(el) {
  let node = el;
  while (node && node !== document.body && node.nodeType === 1) {
    if (typeof node.getAttribute === 'function'
        && node.getAttribute(cfg.ignoreAttribute) === 'true') {
      return true;
    }
    node = node.parentElement;
  }
  return false;
}

function targetInput() {
  try {
    return document.querySelector(cfg.targetSelector);
  } catch {
    return null;
  }
}

function refocusTarget() {
  if (!cfg.autoRefocus) return;
  const el = targetInput();
  if (!isEditable(el)) return;
  try {
    el.focus({ preventScroll: true });
  } catch {
    try { el.focus(); } catch { /* ignore */ }
  }
}

function clearTimer() {
  if (resetTimer) {
    clearTimeout(resetTimer);
    resetTimer = 0;
  }
}

/** Drop all burst state. Optionally reclaim text that leaked into a field. */
function reset({ reclaim = false } = {}) {
  clearTimer();

  const el = leakTarget;
  const text = leakText;

  phase = 'idle';
  buffer = '';
  firstKeyAt = 0;
  lastKeyAt = 0;
  leakTarget = null;
  leakText = '';

  if (!reclaim || !el || !text || !isEditable(el)) return;
  if (document.activeElement !== el) return;

  const value = el.value;
  if (typeof value !== 'string' || !value.endsWith(text)) return;

  try {
    const proto = el.tagName === 'TEXTAREA'
      ? HTMLTextAreaElement.prototype
      : HTMLInputElement.prototype;
    const setter = Object.getOwnPropertyDescriptor(proto, 'value').set;
    setter.call(el, value.slice(0, value.length - text.length));
    el.dispatchEvent(new Event('input', { bubbles: true }));
  } catch {
    // Read-only / detached element — nothing we can safely do.
  }
}

function onTimeout() {
  // A confirmed scanner burst that never sent a terminator still must not leave
  // its payload glued onto whatever the user was typing — but it is a real scan,
  // so emit it (some cheap HID guns ship without a configurable suffix key).
  // An unconfirmed burst is left alone: those are the user's own keystrokes.
  if (phase === 'confirmed' && buffer.length >= cfg.minLength) {
    const code = buffer;
    const duration = lastKeyAt - firstKeyAt;
    reset({ reclaim: true });
    emit(code, duration, false);
    return;
  }
  reset({ reclaim: phase === 'confirmed' });
}

function armReset() {
  clearTimer();
  resetTimer = setTimeout(onTimeout, Math.max(80, cfg.terminatorTimeoutMs));
}

function suppress(e) {
  e.preventDefault();
  e.stopImmediatePropagation();
}

function emit(code, durationMs, byTerminator = true) {
  const ref = dotNetRef;
  if (ref) {
    try {
      ref.invokeMethodAsync('OnScan', { code, durationMs, byTerminator }).catch(() => {});
    } catch {
      // Circuit gone / page unloading.
    }
  }
  refocusTarget();
}

function onKeyDown(e) {
  if (!enabled || !dotNetRef) return;
  if (e.isComposing || e.keyCode === 229) return;            // IME composition
  if (e.ctrlKey || e.altKey || e.metaKey) return;            // shortcuts
  if (e.repeat) return;                                      // held-key auto-repeat
  if (isBlocked()) { reset(); return; }                      // modal / destructive flow

  const active = document.activeElement;

  // 1) The dedicated barcode field belongs to the page: visible manual typing,
  //    Enter/Tab submits through Blazor. Never touch it here.
  if (isEditable(active) && active === targetInput()) { reset(); return; }

  // 2) Explicit opt-out zones (Add/Edit forms, notes, …).
  if (isIgnored(active)) { reset(); return; }

  const key = e.key;
  const now = performance.now();
  const isTerminator = cfg.terminators.includes(key);

  // ── terminator ────────────────────────────────────────────────────────────
  if (isTerminator) {
    if (phase === 'confirmed' && buffer.length >= cfg.minLength) {
      suppress(e);
      const code = buffer;
      const duration = now - firstKeyAt;
      reset({ reclaim: true });
      emit(code, duration);
    } else {
      // Human Enter/Tab — pass through completely untouched.
      reset();
    }
    return;
  }

  // Only single-character keys carry barcode payload.
  if (typeof key !== 'string' || key.length !== 1) return;

  const delta = lastKeyAt > 0 ? now - lastKeyAt : Number.POSITIVE_INFINITY;
  const fast = delta <= cfg.maxInterKeyDelayMs;

  // ── confirmed burst: suppress and accumulate ──────────────────────────────
  if (phase === 'confirmed') {
    suppress(e);
    buffer += key;
    lastKeyAt = now;
    if (buffer.length > cfg.maxLength) {
      reset();
      return;
    }
    armReset();
    return;
  }

  // ── candidate burst: still passing through, watch for confirmation ─────────
  if (phase === 'candidate' && fast) {
    buffer += key;
    lastKeyAt = now;

    if (buffer.length >= cfg.minLength) {
      // Armed. Everything before this key already reached the field and is
      // recorded as `leakText`; this key (and every later one) is swallowed.
      phase = 'confirmed';
      suppress(e);
      leakText = buffer.slice(0, -1);
    }
    armReset();
    return;
  }

  // ── idle, or a slow (human) key: start over quietly, never suppress ────────
  reset();
  phase = 'candidate';
  buffer = key;
  firstKeyAt = now;
  lastKeyAt = now;
  leakTarget = isEditable(active) ? active : null;
  leakText = '';
  armReset();
}

// ── public API (called from .NET via IJSObjectReference) ─────────────────────

export function start(options, ref) {
  cfg = { ...DEFAULTS, ...(options || {}) };
  dotNetRef = ref || null;
  enabled = true;
  if (!started) {
    window.addEventListener('keydown', onKeyDown, true);
    started = true;
  }
}

export function setEnabled(value) {
  enabled = !!value;
  if (!enabled) reset();
}

export function setOptions(options) {
  cfg = { ...cfg, ...(options || {}) };
}

export function focusTarget(selector) {
  if (typeof selector === 'string' && selector.length > 0) cfg.targetSelector = selector;
  refocusTarget();
}

export function clear() {
  reset();
}

export function stop() {
  if (started) {
    window.removeEventListener('keydown', onKeyDown, true);
    started = false;
  }
  reset();
  dotNetRef = null;
}