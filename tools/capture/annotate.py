# -*- coding: utf-8 -*-
"""
تعليق اللقطات بالعربية: إضافة شريط عنوان أعلى كل صورة يحتوي على
رقم الخطوة + عنوانها + شرح بسيط لخطوات الوصول للشاشة.
يُستخدم arabic_reshaper + bidi لتشكيل الحروف العربية وعرضها بشكل صحيح.
"""
import sys
import os
from PIL import Image, ImageDraw, ImageFont
import arabic_reshaper
from bidi.algorithm import get_display

RAW = sys.argv[1]
OUT = sys.argv[2]

FONT_TITLE = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_BODY = r"C:\Windows\Fonts\segoeui.ttf"
FONT_BODY_B = r"C:\Windows\Fonts\segoeuib.ttf"

BRAND = (2, 98, 61)      # --brand-green
BRAND_DARK = (1, 74, 46)
WHITE = (255, 255, 255)
MUTED = (203, 225, 215)
PAGE_BG = (244, 248, 246)

STEPS = [
    {
        "file": "01-start-login-required",
        "title": "الخطوة 1: شاشة البداية",
        "body": "شغّل البرنامج (CleverSys.App) — تظهر شاشة «تسجيل الدخول مطلوب»"
               " لأن الجلسة لم تبدأ بعد، وفي الشريط العلوي يمين زر «دخول».",
        "hint": "الخطوة التالية: اضغط زر «دخول»",
    },
    {
        "file": "02-login-form",
        "title": "الخطوة 2: شاشة تسجيل الدخول",
        "body": "بعد الضغط على «دخول» تفتح شاشة تسجيل الدخول: اكتب اسم المستخدم"
               " وكلمة المرور ثم اضغط زر «دخول».",
        "hint": "الحقول المطلوبة: اسم المستخدم + كلمة المرور",
    },
    {
        "file": "03-login-filled",
        "title": "الخطوة 3: إدخال بيانات الدخول",
        "body": "تم إدخال اسم المستخدم وكلمة المرور في الحقول، والآن اضغط"
               " زر «دخول» الأخضر أسفل النموذج للدخول إلى النظام.",
        "hint": "اضغط «دخول» للدخول إلى النظام",
    },
    {
        "file": "04-home",
        "title": "الخطوة 4: الشاشة الرئيسية بعد الدخول",
        "body": "بعد نجاح الدخول تظهر الشاشة الرئيسية، وفي أعلى اليسار اسم"
               " المستخدم admin ودوره أدمن، والقائمة الجانبية على اليمين.",
        "hint": "القائمة الجانبية: الرئيسية / المبيعات / المشتريات / المنتجات…",
    },
    {
        "file": "05-items",
        "title": "الخطوة 5: شاشة الأصناف",
        "body": "من القائمة الجانبية ← مجموعة «المنتجات» ← اضغط «الأصناف»."
               " تظهر شبكة الأصناف مع لوحة الفئات على اليمين.",
        "hint": "الخطوة التالية: اضغط زر «+ مضافة» أعلى الصفحة",
    },
    {
        "file": "06-item-new",
        "title": "الخطوة 6: شاشة إضافة صنف جديد",
        "body": "بعد الضغط على «+ مضافة» (أو كرت الإطار المنقّط داخل الشبكة) تفتح"
               " شاشة «إضافة صنف جديد» مقسّمة إلى أقسام.",
        "hint": "نفس الوصول: الأصناف → + مضافة",
    },
    {
        "file": "07-item-new-filled",
        "title": "الخطوة 7: تعبئة بيانات الصنف",
        "body": "في «١ البيانات الأساسية»: كود الصنف * واسم الصنف * و"
               "سعر البيع الافتراضي *، ثم «٢ الوحدة الأساسية (عامل التحويل 1)».",
        "hint": "الحقول الإلزامية معلّمة بنجمة *",
    },
]

# تصحيح النصوص التي رُسمت خطأً أعلاه
STEPS[1]["body"] = ("بعد الضغط على «دخول» تفتح شاشة تسجيل الدخول: اكتب اسم "
                   "المستخدم وكلمة المرور ثم اضغط زر الدخول.")
STEPS[5]["body"] = ("بعد الضغط على «+ مضافة» (أو كرت الإطار المنقّط داخل "
                   "الشبكة) تفتح شاشة «إضافة صنف جديد».")


def ar(text):
    """تشكيل النص العربي وعرضه بترتيب صحيح من اليمين لليسار."""
    return get_display(arabic_reshaper.reshape(text))


def font(path, size):
    return ImageFont.truetype(path, size)


def text_size(draw, txt, fnt):
    box = draw.textbbox((0, 0), txt, font=fnt)
    return box[2] - box[0], box[3] - box[1]


def wrap(draw, txt, fnt, max_w):
    """تقسيم النص العربي إلى أسطر بعرض محدد."""
    words = txt.split()
    lines, cur = [], ""
    for w in words:
        trial = (cur + " " + w).strip()
        if text_size(draw, ar(trial), fnt)[0] <= max_w or not cur:
            cur = trial
        else:
            lines.append(cur)
            cur = w
    if cur:
        lines.append(cur)
    return lines


def annotate(spec):
    src = os.path.join(RAW, spec["file"] + ".png")
    img = Image.open(src).convert("RGB")
    W, H = img.size

    f_title = font(FONT_BODY_B, 30)
    f_body = font(FONT_BODY, 21)
    f_hint = font(FONT_BODY, 20)
    f_badge = font(FONT_BODY_B, 26)

    pad = 34
    header_h = 150

    # قياس اللوحة التجريبية لمعرفة ارتفاع الشريط المطلوب
    probe = ImageDraw.Draw(img)
    body_lines = wrap(probe, spec["body"], f_body, W - pad * 2 - 8)
    header_needed = 78 + len(body_lines) * 32 + 46

    header_h = max(header_h, header_needed)

    out = Image.new("RGB", (W, H + header_h), PAGE_BG)
    # شريط علوي بلون الهوية
    bar = Image.new("RGB", (W, header_h), BRAND)
    out.paste(bar, (0, 0))
    out.paste(img, (0, header_h))

    d = ImageDraw.Draw(out)
    # خط فاصل رفيع أسفل الشريط
    d.rectangle([0, header_h - 3, W, header_h], fill=BRAND_DARK)

    # شارة رقم الخطوة على اليمين
    step_no = str(int(spec["file"].split("-")[0]))
    badge_r = 24
    bx = W - pad - badge_r
    by = pad + badge_r
    d.ellipse([bx - badge_r, by - badge_r, bx + badge_r, by + badge_r],
              fill=(255, 255, 255))
    num = step_no
    nb = d.textbbox((0, 0), num, font=f_badge)
    d.text((bx - (nb[2] - nb[0]) / 2 - nb[0], by - (nb[3] - nb[1]) / 2 - nb[1]),
           num, font=f_badge, fill=BRAND)

    # العنوان (يمين) — يترك مكاناً للشارة
    title = ar(spec["title"])
    tb = d.textbbox((0, 0), title, font=f_title)
    tx = W - pad - badge_r * 2 - 14 - (tb[2] - tb[0])
    d.text((tx, pad + 12), title, font=f_title, fill=WHITE)

    # المتن (شرح الخطوات)
    y = pad + 58
    for line in body_lines:
        t = ar(line)
        lb = d.textbbox((0, 0), t, font=f_body)
        d.text((W - pad - (lb[2] - lb[0]), y), t, font=f_body, fill=MUTED)
        y += 32

    # تلميح الخطوة التالية
    y += 4
    hint = spec["hint"] + " ‹"
    ht = ar(hint)
    hb = d.textbbox((0, 0), ht, font=f_hint)
    d.text((W - pad - (hb[2] - hb[0]), y), ht, font=f_hint,
           fill=(255, 214, 102))

    dst = os.path.join(OUT, spec["file"] + ".png")
    out.save(dst)
    print("annotated  " + dst)


os.makedirs(OUT, exist_ok=True)
for s in STEPS:
    annotate(s)
print("DONE")
