import 'dart:async';
import 'dart:math';

import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../data/sale_queue.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'barcode_scan_screen.dart';
import 'receipt_screen.dart';

/// علامة داخلية: الكاشير دوس «عميل جديد آجل» في شيت اختيار العميل.
const Object _newCustomerMarker = Object();

/// نقطة البيع من الموبايل: باركود بالكاميرا أو بحث يدوي، سلة، خصم بسقف،
/// كاش أو آجل، وحفظ الفاتورة على نفس أمر البيع اللي في البرنامج.
///
/// القاعدة اللي الشاشة دي ماشية عليها: كل رقم مهم (السعر، المتاح، الوردية، الخصم
/// المسموح، الضريبة، القيود) جاي من السيرفر — التطبيق بيعرض ويجمع بس.
class SaleScreen extends StatefulWidget {
  const SaleScreen({super.key, required this.state});

  final AppState state;

  @override
  State<SaleScreen> createState() => _SaleScreenState();
}

class _SaleScreenState extends State<SaleScreen> {
  final _searchController = TextEditingController();
  final _paidController = TextEditingController();
  final _invoiceDiscountController = TextEditingController();
  final _notesController = TextEditingController();

  SaleContext? _context;
  ShiftInfo? _shift;

  /// الورديات المفتوحة — بتتجاب لصاحب المحل والمدير بس عشان يختاروا يبيعوا على وردية مين.
  List<ShiftInfo> _openShifts = const [];

  /// الوردية اللي البيعة هتتسجل عليها (صاحب المحل/المدير بس).
  String? _shiftId;

  bool _loading = true;
  bool _busy = false;
  String? _error;
  String? _notice;

  List<SaleDraftLine> _lines = [];
  String? _warehouseId;
  String? _warehouseName;
  String _paymentType = 'cash';
  SaleCustomer? _customer;
  String _clientRequestId = _newRequestId();

  List<SaleItemHit> _hits = [];
  bool _searching = false;
  Timer? _debounce;

  /// قائمة الأصناف اللي الكاشير يتصفحها ويختار منها بإيده (من غير باركود).
  List<SaleItemHit> _browse = const [];
  bool _browseLoading = true;
  bool _showBrowse = true;

  /// محاولة مزامنة دورية للتذاكر المستنية طالما الشاشة مفتوحة —
  /// أول ما الشبكة ترجع التذاكر تترحل لوحدها من غير ما الكاشير يعمل حاجة.
  Timer? _syncTimer;

  int _pending = 0;

  SaleQueue get _queue => SaleQueue(store: widget.state.store, repository: widget.state.repository);

  double get _discountPercent => _context?.cashierDiscountPercent ?? 5;

  double get _subTotal => _lines.fold(0, (sum, l) => sum + l.lineTotal);

  double get _catalogueTotal => _lines.fold(0, (sum, l) => sum + l.cataloguePrice * l.quantity);

  double get _lineDiscountGiven => _lines.fold(0, (sum, l) => sum + l.lineDiscount);

  /// خصم على إجمالي الفاتورة (جنيه) — مش مربوط ببند، ومش بيقدر ينزّل الإجمالي تحت الصفر.
  double get _invoiceDiscount {
    final entered = double.tryParse(_invoiceDiscountController.text.trim()) ?? 0;
    if (entered <= 0) return 0;
    final lineNet = _subTotal;
    return entered > lineNet ? lineNet : entered;
  }

  /// الصافي اللي العميل بيدفعه = إجمالي البنود − خصم الفاتورة.
  double get _netTotal {
    final net = _subTotal - _invoiceDiscount;
    return net < 0 ? 0 : net;
  }

  /// إجمالي الخصم اللي بيتحسب على سقف الكاشير: خصم البنود + خصم الفاتورة.
  double get _discountGiven => _lineDiscountGiven + _invoiceDiscount;

  /// سقف الخصم بالفلوس — الكاشير يشوفه قبل ما ينزّل السعر.
  double get _discountCeiling =>
      double.parse((_catalogueTotal * _discountPercent / 100).toStringAsFixed(2));

  bool get _needsManagerApproval =>
      _discountGiven > _discountCeiling + 0.01 && !(widget.state.canApproveDiscount);

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _load();
      _loadBrowse();
    });
    _syncTimer = Timer.periodic(const Duration(seconds: 60), (_) {
      if (!mounted || _pending == 0 || _busy) return;
      unawaited(_syncPending());
    });
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _syncTimer?.cancel();
    _searchController.dispose();
    _paidController.dispose();
    _invoiceDiscountController.dispose();
    _notesController.dispose();
    super.dispose();
  }

  static String _newRequestId() {
    final random = Random.secure();
    final stamp = DateTime.now().microsecondsSinceEpoch.toRadixString(16);
    final noise = List.generate(4, (_) => random.nextInt(1 << 16).toRadixString(16).padLeft(4, '0')).join();
    return '$stamp-$noise';
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final context = await widget.state.repository.saleContext();

      // الوردية: قراءة بس. لو مفيش وردية مفتوحة بنعرض رسالة إنها بتتفتح من
      // البرنامج على الكمبيوتر — مفيش أي إجراء فتح أو قفل من التطبيق.
      ShiftInfo? shift;
      try {
        shift = await widget.state.repository.currentShift();
      } on ApiException {
        shift = null;
      }

      // صاحب المحل والمدير يقدروا يبيعوا على أي وردية مفتوحة، فبنجيب الورديات
      // المفتوحة كلها ونختار واحدة. الكاشير مبيطلبش القائمة أصلًا.
      var openShifts = const <ShiftInfo>[];
      if (widget.state.isManagerOrAdmin) {
        try {
          openShifts = await widget.state.repository.openShifts();
        } on ApiException {
          openShifts = const <ShiftInfo>[];
        }
      }

      if (!mounted) return;

      final savedWarehouse = widget.state.prefs.getString('saleWarehouseId');
      final savedWarehouseName = widget.state.prefs.getString('saleWarehouseName');

      setState(() {
        _context = context;
        _shift = shift;
        _openShifts = openShifts;
        _shiftId = _pickShiftId(openShifts, shift);

        if (context.warehouses.length == 1) {
          _warehouseId = context.warehouses.first.id;
          _warehouseName = context.warehouses.first.name;
        } else if (savedWarehouse != null &&
            context.warehouses.any((w) => w.id == savedWarehouse)) {
          _warehouseId = savedWarehouse;
          _warehouseName = savedWarehouseName;
        } else if (context.defaultWarehouseId != null) {
          _warehouseId = context.defaultWarehouseId;
          _warehouseName = context.warehouses
              .firstWhere((w) => w.id == context.defaultWarehouseId,
                  orElse: () => context.warehouses.first)
              .name;
        }

        _loading = false;
      });

      await _refreshPending();
      unawaited(_syncPending());
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
        _loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = '$e';
        _loading = false;
      });
    }
  }

  /// الوردية اللي البيعة هتتسجل عليها لصاحب المحل/المدير:
  /// بنحتفظ بالاختيار السابق لو لسه مفتوح، وإلا ورديته هو، وإلا أول وردية مفتوحة.
  String? _pickShiftId(List<ShiftInfo> openShifts, ShiftInfo? ownShift) {
    if (openShifts.isEmpty) return null;

    final previous = _shiftId;
    if (previous != null && openShifts.any((s) => s.id == previous)) {
      return previous;
    }

    if (ownShift != null && openShifts.any((s) => s.id == ownShift.id)) {
      return ownShift.id;
    }

    return openShifts.first.id;
  }

  /// الوردية المختارة حاليًا من قائمة الورديات المفتوحة (null لو مفيش).
  ShiftInfo? get _selectedShift {
    final id = _shiftId;
    if (id == null) return null;
    for (final shift in _openShifts) {
      if (shift.id == id) return shift;
    }
    return null;
  }

  /// قائمة الورديات المفتوحة — بتظهر لصاحب المحل والمدير بس.
  Future<void> _pickShift() async {
    if (_openShifts.isEmpty) return;

    final chosen = await showModalBottomSheet<String>(
      context: context,
      builder: (sheetContext) => SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Padding(
              padding: EdgeInsets.all(14),
              child: Text(
                'اختار الوردية اللي البيعة تتسجل عليها',
                style: TextStyle(fontWeight: FontWeight.w700),
              ),
            ),
            ..._openShifts.map(
              (shift) => ListTile(
                leading: Icon(
                  shift.id == _shiftId ? Icons.radio_button_checked : Icons.radio_button_unchecked,
                  color: shift.id == _shiftId ? CleverColors.brandGreen : CleverColors.textMuted,
                ),
                title: Text(shift.cashierName.isEmpty ? 'وردية' : shift.cashierName),
                subtitle: Text(
                  'مفتوحة ${formatTime(shift.openedAt)} · بداية ${formatMoney(shift.openingBalance)} ج.م.',
                ),
                onTap: () => Navigator.of(sheetContext).pop(shift.id),
              ),
            ),
          ],
        ),
      ),
    );

    if (chosen != null && mounted) {
      setState(() => _shiftId = chosen);
    }
  }

  Future<void> _refreshPending() async {
    final count = await _queue.pendingCount();
    if (!mounted) return;
    setState(() => _pending = count);
  }

  Future<void> _syncPending() async {
    if (_pending == 0) return;
    try {
      final result = await _queue.sync();
      if (!mounted) return;
      await _refreshPending();
      if (result.synced > 0 && mounted) {
        setState(() => _notice = 'اتزامنت ${result.synced} تذكرة محفوظة على الموبايل.');
      }
    } catch (_) {
      // المزامنة هتحصل تاني بعد أول عملية بيع أو لما يفتح الشاشة.
    }
  }

  // ── البحث والباركود ────────────────────────────────────────────────────

  void _onSearchChanged(String value) {
    _debounce?.cancel();
    final term = value.trim();
    if (term.isEmpty) {
      setState(() {
        _hits = [];
        _searching = false;
      });
      return;
    }

    _debounce = Timer(const Duration(milliseconds: 350), () => _search(term));
  }

  /// تحميل قائمة الأصناف للتصفح اليدوي.
  Future<void> _loadBrowse() async {
    if (!mounted) return;
    setState(() => _browseLoading = true);
    try {
      final items = await widget.state.repository.browseSaleItems(limit: 60);
      if (!mounted) return;
      setState(() {
        _browse = items;
        _browseLoading = false;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() => _browseLoading = false);
    }
  }

  Future<void> _search(String term) async {
    setState(() {
      _searching = true;
      _error = null;
    });

    try {
      final hits = await widget.state.repository.searchSaleItems(term);
      if (!mounted) return;
      setState(() {
        _hits = hits;
        _searching = false;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
        _hits = [];
        _searching = false;
      });
    }
  }

  Future<void> _scan() async {
    final code = await Navigator.of(context).push<String>(
      MaterialPageRoute(builder: (_) => const BarcodeScanScreen()),
    );

    if (code == null || code.trim().isEmpty) return;
    await _addByBarcode(code.trim());
  }

  Future<void> _addByBarcode(String code) async {
    FocusScope.of(context).unfocus();
    setState(() {
      _error = null;
      _notice = null;
    });

    try {
      final hit = await widget.state.repository.itemByBarcode(code);
      _upsert(
        hit.item,
        unitId: hit.itemUnitId,
        price: hit.unitPriceOverride,
        quantity: hit.quantityOverride,
        variant: hit.variantDescription,
        barcode: code,
      );
      if (mounted) setState(() => _notice = 'أُضيف: ${hit.item.name}');
    } on ApiException catch (e) {
      // الصنف الموقوف بيرجع من السيرفر برسالة واضحة — بنعرضها زي ما هي.
      if (mounted) setState(() => _error = e.message);
    }
  }

  Future<void> _addHit(SaleItemHit hit) async {
    FocusScope.of(context).unfocus();
    setState(() => _error = null);

    try {
      final details = await widget.state.repository.saleItem(hit.id);
      _upsert(details);
      if (!mounted) return;
      _searchController.clear();
      setState(() => _hits = []);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    }
  }

  void _upsert(
    SaleItemDetails item, {
    String? unitId,
    double? price,
    double? quantity,
    String? variant,
    String? barcode,
  }) {
    if (!item.isActive) {
      setState(() => _error = 'الصنف «${item.name}» موقوف — مش متاح للبيع.');
      return;
    }

    final unit = item.units.firstWhere(
      (u) => u.id == unitId,
      orElse: () => item.baseUnit ??
          SaleUnit(id: '', name: item.unitName, conversionFactor: 1, sellingPrice: item.sellingPrice),
    );

    final qty = quantity ?? 1;
    final existingIndex = _lines.indexWhere((l) =>
        l.itemId == item.id &&
        l.itemUnitId == unit.id &&
        (l.variantDescription ?? '') == (variant ?? ''));

    setState(() {
      if (existingIndex >= 0) {
        final existing = _lines[existingIndex];
        final updated = List<SaleDraftLine>.of(_lines);
        updated[existingIndex] = existing.copyWith(quantity: existing.quantity + qty);
        _lines = updated;
      } else {
        _lines = [
          ..._lines,
          SaleDraftLine(
            itemId: item.id,
            itemUnitId: unit.id,
            itemName: item.name,
            unitName: unit.name,
            quantity: qty,
            // عميل الجملة بياخد سعر الجملة لو الوحدة لها سعر جملة (نفس قاعدة السيرفر).
            unitPrice: price ?? unit.priceFor(wholesale: _customer?.isWholesale ?? false),
            cataloguePrice: unit.sellingPrice,
            scannedBarcode: barcode,
            variantDescription: variant,
          ),
        ];
      }
    });
  }

  // ── السلة ──────────────────────────────────────────────────────────────

  /// خطوة زر +/- : نص كيلو للبند الموزون، ووحدة كاملة للباقي.
  double _lineStep(SaleDraftLine line) => saleMeasurementStep(line.unitName);

  void _stepQuantity(SaleDraftLine line, double delta) {
    final next = line.quantity + delta;
    if (next <= 0) {
      _removeLine(line);
      return;
    }

    setState(() {
      _lines = _lines
          .map((l) => identical(l, line) ? l.copyWith(quantity: next) : l)
          .toList();
    });
  }

  void _removeLine(SaleDraftLine line) {
    setState(() => _lines = _lines.where((l) => !identical(l, line)).toList());
  }

  Future<void> _editLine(SaleDraftLine line) async {
    final quantityController = TextEditingController(text: formatQty(line.quantity));
    final priceController = TextEditingController(text: line.unitPrice.toStringAsFixed(2));
    // نوع القياس من اسم الوحدة: بند بالكيلو ياخد وزن، وبالمتر ياخد طول، وغيره عدد صحيح.
    final kind = saleMeasurementKind(line.unitName);
    final quickQuantities = kind == saleMeasurementWeight
        ? const [0.25, 0.5, 1.0, 2.0]
        : kind == saleMeasurementLength
            ? const [0.5, 1.0, 2.5, 5.0]
            : const [1.0, 2.0, 5.0, 10.0];

    final saved = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text(line.itemName),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextField(
              controller: quantityController,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: InputDecoration(
                labelText: '${saleMeasurementLabel(kind)} (${line.unitName})',
                helperText: kind == saleMeasurementCount
                    ? 'عدد صحيح'
                    : '${saleMeasurementDecimals(kind)} خانات عشرية كحد أقصى',
              ),
            ),
            const SizedBox(height: 8),
            Wrap(
              spacing: 8,
              children: [
                for (final quick in quickQuantities)
                  ActionChip(
                    label: Text(formatQty(quick)),
                    onPressed: () => quantityController.text = formatQty(quick),
                  ),
              ],
            ),
            const SizedBox(height: 10),
            TextField(
              controller: priceController,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: InputDecoration(
                labelText: 'سعر البيع',
                helperText: 'السعر الأصلي ${formatMoney(line.cataloguePrice)}',
              ),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('إلغاء'),
          ),
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('حفظ'),
          ),
        ],
      ),
    );

    if (saved != true) return;

    final quantity = double.tryParse(quantityController.text.trim());
    final price = double.tryParse(priceController.text.trim());

    if (quantity == null || quantity <= 0) {
      setState(() => _error = 'الكمية لازم تكون أكبر من صفر.');
      return;
    }

    // نفس تقريب السيرفر: الوزن ٣ خانات، الطول خانتين، العدد بدون كسور.
    final rounded = roundSaleQuantity(quantity, kind);
    if (rounded <= 0) {
      setState(() => _error = 'الكمية أقل من أقل وحدة قياس مسموحة (${saleMeasurementLabel(kind)}).');
      return;
    }

    if (price == null || price < 0) {
      setState(() => _error = 'السعر لازم يكون رقم صفر أو أكبر.');
      return;
    }

    setState(() {
      _lines = _lines
          .map((l) => identical(l, line) ? l.copyWith(quantity: rounded, unitPrice: price) : l)
          .toList();
      _error = null;
    });
  }

  void _resetCart() {
    setState(() {
      _lines = [];
      _customer = null;
      _paymentType = 'cash';
      _paidController.clear();
      _invoiceDiscountController.clear();
      _notesController.clear();
      _clientRequestId = _newRequestId();
      _hits = [];
      _searchController.clear();
    });
  }

  // ── الدفع والحفظ ───────────────────────────────────────────────────────

  Future<void> _openPayment() async {
    if (_lines.isEmpty) {
      setState(() => _error = 'السلة فاضية — امسح باركود أو ابحث عن صنف الأول.');
      return;
    }

    if (_warehouseId == null) {
      setState(() => _error = 'اختر المخزن أولاً.');
      return;
    }

    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: CleverColors.sand,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(kRadius)),
      ),
      builder: (_) => StatefulBuilder(
        builder: (sheetContext, setSheetState) {
          Future<void> refresh() async => setSheetState(() {});

          return Padding(
            padding: EdgeInsets.only(
              bottom: MediaQuery.of(sheetContext).viewInsets.bottom,
            ),
            child: SingleChildScrollView(
              padding: const EdgeInsets.all(16),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text('إتمام البيع',
                      style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
                  const SizedBox(height: 12),
                  if ((_context?.warehouses.length ?? 0) > 1) ...[
                    DropdownButtonFormField<String>(
                      initialValue: _warehouseId,
                      decoration: const InputDecoration(labelText: 'المخزن'),
                      items: [
                        for (final warehouse in _context!.warehouses)
                          DropdownMenuItem(value: warehouse.id, child: Text(warehouse.name)),
                      ],
                      onChanged: (value) async {
                        if (value == null) return;
                        setState(() {
                          _warehouseId = value;
                          _warehouseName = _context!.warehouses
                              .firstWhere((w) => w.id == value)
                              .name;
                        });
                        await widget.state.prefs.setString('saleWarehouseId', value);
                        await widget.state.prefs
                            .setString('saleWarehouseName', _warehouseName ?? '');
                        await refresh();
                      },
                    ),
                    const SizedBox(height: 10),
                  ],
                  SegmentedButton<String>(
                    segments: const [
                      ButtonSegment(value: 'cash', label: Text('كاش'), icon: Icon(Icons.payments_outlined)),
                      ButtonSegment(value: 'credit', label: Text('آجل'), icon: Icon(Icons.schedule)),
                    ],
                    selected: {_paymentType},
                    onSelectionChanged: (value) async {
                      setState(() {
                        _paymentType = value.first;
                        if (_paymentType == 'cash') {
                          _customer = null;
                          _paidController.clear();
                        }
                      });
                      await refresh();
                    },
                  ),
                  const SizedBox(height: 10),
                  if (_paymentType == 'credit') ...[
                    _customerTile(onTap: () async {
                      final customer = await _pickCustomer();
                      if (customer != null) {
                        setState(() => _customer = customer);
                        await refresh();
                      }
                    }),
                    if (_customer != null && _customer!.exceedsLimit(_subTotal))
                      Container(
                        margin: const EdgeInsets.only(top: 8),
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: CleverColors.brandOrangeSoft,
                          borderRadius: BorderRadius.circular(kRadiusXs),
                        ),
                        child: Row(
                          children: [
                            const Icon(Icons.warning_amber_rounded,
                                size: 18, color: CleverColors.brandOrangeHover),
                            const SizedBox(width: 8),
                            Expanded(
                              child: Text(
                                'تنبيه: رصيد العميل ${formatMoney(_customer!.balance)} وحد الائتمان '
                                '${formatMoney(_customer!.creditLimit)} — الفاتورة دي هتعدّي الحد.',
                                style: const TextStyle(
                                    fontSize: 12, color: CleverColors.brandOrangeHover, height: 1.6),
                              ),
                            ),
                          ],
                        ),
                      ),
                    const SizedBox(height: 10),
                    TextField(
                      controller: _paidController,
                      keyboardType: const TextInputType.numberWithOptions(decimal: true),
                      decoration: const InputDecoration(labelText: 'المقدَّم الآن (اختياري)'),
                      onChanged: (_) => setSheetState(() {}),
                    ),
                    const SizedBox(height: 6),
                    Text(
                      'المتبقي على العميل: ${formatMoney(_creditRemaining)} ج.م.',
                      style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                    ),
                  ],
                  const SizedBox(height: 10),
                  TextField(
                    controller: _invoiceDiscountController,
                    keyboardType: const TextInputType.numberWithOptions(decimal: true),
                    decoration: const InputDecoration(
                      labelText: 'خصم على الفاتورة (جنيه) — اختياري',
                      helperText: 'بيتخصم من إجمالي التذكرة بعد خصومات البنود.',
                    ),
                    onChanged: (_) => setSheetState(() {}),
                  ),
                  const SizedBox(height: 10),
                  TextField(
                    controller: _notesController,
                    decoration: const InputDecoration(labelText: 'ملاحظات (اختياري)'),
                  ),
                  const SizedBox(height: 14),
                  Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: CleverColors.card,
                      borderRadius: BorderRadius.circular(kRadiusXs),
                      border: Border.all(color: CleverColors.line),
                    ),
                    child: Column(
                      children: [
                        _sheetRow('الإجمالي', _subTotal, strong: true),
                        if (_lineDiscountGiven > 0) _sheetRow('خصم البنود', _lineDiscountGiven),
                        if (_invoiceDiscount > 0) _sheetRow('خصم الفاتورة', _invoiceDiscount),
                        if (_discountGiven > 0) _sheetRow('الصافي المستحق', _netTotal, strong: true),
                        _sheetRow(
                          'سقف الخصم المسموح (${formatQty(_discountPercent)}%)',
                          _discountCeiling,
                          muted: true,
                        ),
                        if (_paymentType == 'credit')
                          _sheetRow('المتبقي على العميل', _creditRemaining),
                      ],
                    ),
                  ),
                  if (_needsManagerApproval) ...[
                    const SizedBox(height: 10),
                    Container(
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: CleverColors.dangerSoft,
                        borderRadius: BorderRadius.circular(kRadiusXs),
                      ),
                      child: const Text(
                        'الخصم أكبر من المسموح للكاشير — محتاج كلمة مرور مدير عشان تكمل.',
                        style: TextStyle(fontSize: 12, color: CleverColors.danger, height: 1.6),
                      ),
                    ),
                  ],
                  const SizedBox(height: 14),
                  FilledButton(
                    onPressed: _busy
                        ? null
                        : () async {
                            final navigator = Navigator.of(sheetContext);
                            if (_needsManagerApproval) {
                              final approval = await _askManagerApproval();
                              if (approval == null) return;
                              navigator.pop();
                              await _submit(
                                managerUsername: approval.$1,
                                managerPassword: approval.$2,
                              );
                            } else {
                              navigator.pop();
                              await _submit();
                            }
                          },
                    child: Text(_busy
                        ? 'جارٍ الحفظ…'
                        : (_needsManagerApproval ? 'موافقة مدير وإتمام البيع' : 'إتمام البيع')),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );
  }

  double get _creditRemaining {
    final paid = double.tryParse(_paidController.text.trim()) ?? 0;
    final remaining = _netTotal - paid;
    return remaining < 0 ? 0 : remaining;
  }

  Widget _sheetRow(String label, double value, {bool strong = false, bool muted = false}) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 3),
      child: Row(
        children: [
          Expanded(
            child: Text(
              label,
              style: TextStyle(
                fontSize: muted ? 12 : 14,
                color: muted ? CleverColors.textMuted : CleverColors.text,
                fontWeight: strong ? FontWeight.w800 : FontWeight.w500,
              ),
            ),
          ),
          Text(
            '${formatMoney(value)} ج.م.',
            style: TextStyle(
              fontSize: strong ? 16 : 13,
              fontWeight: strong ? FontWeight.w800 : FontWeight.w600,
              color: strong ? CleverColors.brandGreen : CleverColors.text,
            ),
          ),
        ],
      ),
    );
  }

  Widget _customerTile({required VoidCallback onTap}) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(kRadiusXs),
      child: Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: CleverColors.card,
          borderRadius: BorderRadius.circular(kRadiusXs),
          border: Border.all(color: CleverColors.line),
        ),
        child: Row(
          children: [
            const Icon(Icons.person_outline, size: 18, color: CleverColors.textMuted),
            const SizedBox(width: 8),
            Expanded(
              child: Text(
                _customer?.displayName ?? 'اختر عميل البيع الآجل',
                style: TextStyle(
                  color: _customer == null ? CleverColors.textMuted : CleverColors.text,
                ),
              ),
            ),
            if (_customer != null)
              Text(
                'عليه ${formatMoney(_customer!.balance)}',
                style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
              ),
            const Icon(Icons.chevron_left, color: CleverColors.textMuted),
          ],
        ),
      ),
    );
  }

  Future<SaleCustomer?> _pickCustomer() async {
    final controller = TextEditingController();
    List<SaleCustomer> results = [];
    var loading = false;
    var loaded = false;

    final selected = await showModalBottomSheet<Object>(
      context: context,
      isScrollControlled: true,
      builder: (sheetContext) => StatefulBuilder(
        builder: (sheetContext, setSheetState) {
          Future<void> search(String term) async {
            setSheetState(() => loading = true);
            try {
              final found = await widget.state.repository.searchSaleCustomers(term);
              setSheetState(() {
                results = found;
                loading = false;
              });
            } on ApiException {
              setSheetState(() => loading = false);
            }
          }

          if (!loaded && !loading) {
            loaded = true;
            unawaited(search(''));
          }

          return Padding(
            padding: EdgeInsets.only(bottom: MediaQuery.of(sheetContext).viewInsets.bottom),
            child: SizedBox(
              height: 420,
              child: Column(
                children: [
                  ListTile(
                    leading: const Icon(Icons.person_add_alt_1, color: CleverColors.brandOrangeHover),
                    title: const Text('عميل جديد آجل'),
                    subtitle: const Text(
                      'افتح ملفه من هنا وكمّل البيعة على طول',
                      style: TextStyle(fontSize: 11),
                    ),
                    onTap: () => Navigator.of(sheetContext).pop(_newCustomerMarker),
                  ),
                  const Divider(height: 1),
                  Padding(
                    padding: const EdgeInsets.all(12),
                    child: TextField(
                      controller: controller,
                      decoration: const InputDecoration(
                        labelText: 'ابحث باسم العميل أو الكود',
                        prefixIcon: Icon(Icons.search),
                      ),
                      onChanged: (value) => search(value),
                    ),
                  ),
                  if (loading) const LinearProgressIndicator(minHeight: 2),
                  Expanded(
                    child: ListView.separated(
                      itemCount: results.length,
                      separatorBuilder: (_, __) => const Divider(height: 1),
                      itemBuilder: (_, index) {
                        final customer = results[index];
                        return ListTile(
                          title: Text(customer.displayName),
                          subtitle: Text(
                            'عليه ${formatMoney(customer.balance)} · الحد ${formatMoney(customer.creditLimit)}',
                            style: const TextStyle(fontSize: 11),
                          ),
                          trailing: customer.exceedsLimit(_subTotal)
                              ? const Icon(Icons.warning_amber_rounded,
                                  color: CleverColors.brandOrangeHover, size: 18)
                              : null,
                          onTap: () => Navigator.of(sheetContext).pop(customer),
                        );
                      },
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );

    if (identical(selected, _newCustomerMarker)) {
      return _createCustomer();
    }

    return selected is SaleCustomer ? selected : null;
  }

  /// فتح ملف عميل آجل جديد من الموبايل — الاسم إلزامي، والموبايل بيستخدم للبحث
  /// عن ملف قديم بنفس الرقم قبل ما السيرفر يفتح ملف مكرر.
  Future<SaleCustomer?> _createCustomer() async {
    final nameController = TextEditingController();
    final companyController = TextEditingController();
    final mobileController = TextEditingController();
    final limitController = TextEditingController(text: '0');

    final saved = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('عميل آجل جديد'),
        content: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextField(
                controller: nameController,
                decoration: const InputDecoration(labelText: 'اسم العميل *'),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: companyController,
                decoration: const InputDecoration(labelText: 'اسم الشركة (اختياري)'),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: mobileController,
                keyboardType: TextInputType.phone,
                decoration: const InputDecoration(
                  labelText: 'الموبايل',
                  helperText: 'لو الرقم مسجّل قبل كده هنستخدم ملفه القديم',
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: limitController,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                decoration: const InputDecoration(
                  labelText: 'حد الائتمان',
                  helperText: 'صفر معناه مفيش حد — البيع الآجل مفتوح',
                ),
              ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('إلغاء'),
          ),
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('فتح الملف'),
          ),
        ],
      ),
    );

    if (saved != true) return null;

    final name = nameController.text.trim();
    if (name.length < 2) {
      setState(() => _error = 'اسم العميل مطلوب (حرفين على الأقل).');
      return null;
    }

    final creditLimit = double.tryParse(limitController.text.trim()) ?? 0;
    if (creditLimit < 0) {
      setState(() => _error = 'حد الائتمان لا يمكن يكون بالسالب.');
      return null;
    }

    try {
      final created = await widget.state.repository.createSaleCustomer(
        name: name,
        companyName: companyController.text,
        mobile: mobileController.text,
        creditLimit: creditLimit,
      );

      setState(() {
        _customer = created.customer;
        _error = created.existing
            ? 'الرقم مسجّل قبل كده — فتحنا ملف ${created.customer.displayName} الموجود.'
            : null;
      });

      return created.customer;
    } on ApiException catch (e) {
      setState(() => _error = e.message);
      return null;
    }
  }

  Future<(String, String)?> _askManagerApproval() async {
    final usernameController = TextEditingController();
    final passwordController = TextEditingController();

    final approved = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('موافقة مدير'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Text(
              'الخصم أكبر من المسموح للكاشير. المدير أو صاحب المحل يكتب اسم المستخدم وكلمة المرور.',
              style: TextStyle(fontSize: 12, height: 1.6),
            ),
            const SizedBox(height: 12),
            TextField(
              controller: usernameController,
              decoration: const InputDecoration(labelText: 'اسم مستخدم المدير'),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: passwordController,
              obscureText: true,
              decoration: const InputDecoration(labelText: 'كلمة المرور'),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('إلغاء'),
          ),
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('موافقة'),
          ),
        ],
      ),
    );

    if (approved != true) return null;

    final username = usernameController.text.trim();
    final password = passwordController.text;
    if (username.isEmpty || password.isEmpty) {
      setState(() => _error = 'اسم المستخدم وكلمة المرور مطلوبين لموافقة المدير.');
      return null;
    }

    return (username, password);
  }

  Future<bool> _confirmExpiredLots(String message) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('بضاعة منتهية الصلاحية'),
        content: Text(message, style: const TextStyle(height: 1.7)),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('رجوع'),
          ),
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('أكد البيع'),
          ),
        ],
      ),
    );

    return confirmed == true;
  }

  SaleDraft _buildDraft() => SaleDraft(
        clientRequestId: _clientRequestId,
        warehouseId: _warehouseId ?? '',
        warehouseName: _warehouseName ?? '',
        paymentType: _paymentType,
        customerId: _customer?.id,
        customerName: _customer?.displayName,
        shiftId: widget.state.isManagerOrAdmin ? _shiftId : null,
        paidAmount: double.tryParse(_paidController.text.trim()) ?? 0,
        invoiceDiscount: _invoiceDiscount,
        notes: _notesController.text,
        lines: List<SaleDraftLine>.of(_lines),
      );

  Future<void> _submit({String? managerUsername, String? managerPassword}) async {
    if (_busy) return;

    if (_lines.isEmpty) {
      setState(() => _error = 'السلة فاضية.');
      return;
    }

    if (_warehouseId == null) {
      setState(() => _error = 'اختر المخزن أولاً.');
      return;
    }

    if (_paymentType == 'credit' && _customer == null) {
      setState(() => _error = 'البيع الآجل يتطلب اختيار عميل.');
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
      _notice = null;
    });

    var allowExpiredLots = false;

    try {
      while (true) {
        final draft = _buildDraft();

        try {
          final receipt = await widget.state.repository.createSale(
            draft,
            managerUsername: managerUsername,
            managerPassword: managerPassword,
            allowExpiredLots: allowExpiredLots,
          );

          if (!mounted) return;
          _resetCart();
          await _showReceipt(receipt: receipt);
          await _refreshPending();
          return;
        } on ApiException catch (e) {
          if (e.needsExpiredLotsConfirmation && !allowExpiredLots) {
            final confirmed = await _confirmExpiredLots(e.message);
            if (!confirmed) return;
            allowExpiredLots = true;
            continue;
          }

          if (e.isNetwork) {
            // الشبكة قطعت: التذكرة بتتحفظ على الموبايل بنفس clientRequestId،
            // والسيرفر بيرجّع نفس الفاتورة لو استلمها مرتين.
            await _queue.enqueue(draft);
            if (!mounted) return;
            _resetCart();
            await _showReceipt(pending: draft);
            await _refreshPending();
            return;
          }

          if (mounted) setState(() => _error = e.message);
          return;
        }
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _showReceipt({SaleReceipt? receipt, SaleDraft? pending}) async {
    if (!mounted) return;
    await Navigator.of(context).push(
      MaterialPageRoute(
        builder: (_) => ReceiptScreen(
          state: widget.state,
          receipt: receipt,
          pendingDraft: pending,
        ),
      ),
    );
    await _load();
  }

  Future<void> _openPendingSheet() async {
    final pending = await _queue.pending();

    if (!mounted) return;

    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      builder: (sheetContext) => StatefulBuilder(
        builder: (sheetContext, setSheetState) => SizedBox(
          height: 460,
          child: Column(
            children: [
              Padding(
                padding: const EdgeInsets.all(14),
                child: Row(
                  children: [
                    const Icon(Icons.cloud_upload_outlined, color: CleverColors.brandGreen),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        'تذاكر مستنية المزامنة (${pending.length})',
                        style: const TextStyle(fontWeight: FontWeight.w800),
                      ),
                    ),
                    TextButton(
                      onPressed: () async {
                        await _syncPending();
                        if (sheetContext.mounted) Navigator.of(sheetContext).pop();
                      },
                      child: const Text('زامن الآن'),
                    ),
                  ],
                ),
              ),
              const Divider(height: 1),
              Expanded(
                child: pending.isEmpty
                    ? const Center(child: Text('مفيش تذاكر مستنية — كله متزامن.'))
                    : ListView.separated(
                        itemCount: pending.length,
                        separatorBuilder: (_, __) => const Divider(height: 1),
                        itemBuilder: (_, index) {
                          final item = pending[index];
                          return ListTile(
                            title: Text('${formatMoney(item.draft.subTotal)} ج.م. · '
                                '${item.draft.lines.length} صنف'),
                            subtitle: Text(
                              item.lastError == null
                                  ? 'محفوظة ${formatDate(item.createdAt)} ${formatTime(item.createdAt)}'
                                  : 'آخر محاولة: ${item.lastError}',
                              style: TextStyle(
                                fontSize: 11,
                                color: item.lastError == null
                                    ? CleverColors.textMuted
                                    : CleverColors.danger,
                              ),
                            ),
                            trailing: IconButton(
                              tooltip: 'حذف التذكرة',
                              icon: const Icon(Icons.delete_outline, color: CleverColors.danger),
                              onPressed: () async {
                                await _queue.discard(item.clientRequestId);
                                await _refreshPending();
                                if (sheetContext.mounted) Navigator.of(sheetContext).pop();
                              },
                            ),
                          );
                        },
                      ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  // ── الواجهة ────────────────────────────────────────────────────────────

  @override
  Widget build(BuildContext context) {
    if (_loading) {
      return const LoadingBox();
    }

    // صاحب المحل والمدير يقدروا يبيعوا على أي وردية مفتوحة حتى لو مالهمش وردية باسمهم.
    final canSellOnOpenShift = widget.state.isManagerOrAdmin && _openShifts.isNotEmpty;

    if (_shift == null && !canSellOnOpenShift) {
      return RefreshIndicator(
        color: CleverColors.brandGreen,
        onRefresh: _load,
        child: ListView(
          children: [
            SizedBox(height: MediaQuery.of(context).size.height * 0.2),
            StateMessage(
              icon: Icons.lock_outline,
              message: 'مفيش وردية مفتوحة — فتح الوردية وقفلها بيحصل من برنامج كليفر '
                  'على الكمبيوتر بس.\nاطلب من صاحب المحل يفتح ورديتك من هناك.',
              onRetry: _load,
              retryLabel: 'تحديث',
            ),
          ],
        ),
      );
    }

    final searching = _searchController.text.trim().isNotEmpty;

    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text('بيع'),
            Text(
              _warehouseName == null ? 'اختر المخزن' : _warehouseName!,
              style: const TextStyle(
                  fontSize: 11, fontWeight: FontWeight.w400, color: Colors.white70),
            ),
          ],
        ),
        actions: [
          if (_pending > 0)
            IconButton(
              tooltip: 'تذاكر مستنية المزامنة',
              onPressed: _openPendingSheet,
              icon: Badge(
                label: Text('$_pending'),
                child: const Icon(Icons.cloud_upload_outlined),
              ),
            ),
          IconButton(
            tooltip: _showBrowse ? 'السلة' : 'كل الأصناف',
            onPressed: () => setState(() => _showBrowse = !_showBrowse),
            icon: Badge(
              isLabelVisible: _lines.isNotEmpty,
              label: Text('${_lines.length}'),
              child: Icon(_showBrowse ? Icons.shopping_cart_outlined : Icons.inventory_2_outlined),
            ),
          ),
          IconButton(
            tooltip: 'تحديث',
            onPressed: _load,
            icon: const Icon(Icons.refresh),
          ),
        ],
      ),
      body: Column(
        children: [
          if (_error != null)
            _banner(_error!, CleverColors.dangerSoft, CleverColors.danger,
                onClose: () => setState(() => _error = null)),
          if (_notice != null)
            _banner(_notice!, CleverColors.brandGreenSoft, CleverColors.brandGreen,
                onClose: () => setState(() => _notice = null)),
          Padding(
            padding: const EdgeInsets.fromLTRB(12, 12, 12, 6),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: _searchController,
                    textInputAction: TextInputAction.search,
                    decoration: const InputDecoration(
                      hintText: 'ابحث بالاسم أو الكود…',
                      prefixIcon: Icon(Icons.search),
                    ),
                    onChanged: _onSearchChanged,
                    onSubmitted: (value) async {
                      final term = value.trim();
                      if (term.isEmpty) return;
                      final hits = await widget.state.repository.searchSaleItems(term);
                      if (hits.length == 1 && mounted) {
                        await _addHit(hits.first);
                      }
                    },
                  ),
                ),
                const SizedBox(width: 8),
                SizedBox(
                  height: 52,
                  width: 56,
                  child: FilledButton(
                    style: FilledButton.styleFrom(
                      padding: EdgeInsets.zero,
                      backgroundColor: CleverColors.brandOrange,
                    ),
                    onPressed: _scan,
                    child: const Icon(Icons.qr_code_scanner, color: Colors.black87),
                  ),
                ),
              ],
            ),
          ),
          Expanded(
            child: searching
                ? _buildSearchResults()
                : (_showBrowse ? _buildBrowse() : _buildCart()),
          ),
          _buildFooter(),
        ],
      ),
    );
  }

  Widget _banner(String text, Color background, Color foreground, {VoidCallback? onClose}) {
    return Container(
      width: double.infinity,
      color: background,
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      child: Row(
        children: [
          Expanded(
            child: Text(text, style: TextStyle(fontSize: 12, color: foreground, height: 1.6)),
          ),
          if (onClose != null)
            GestureDetector(
              onTap: onClose,
              child: Icon(Icons.close, size: 16, color: foreground),
            ),
        ],
      ),
    );
  }

  Widget _buildSearchResults() {
    if (_searching) {
      return const Center(child: CircularProgressIndicator(color: CleverColors.brandGreen));
    }

    if (_hits.isEmpty) {
      return const StateMessage(
        icon: Icons.search_off,
        message: 'مفيش نتائج. جرّب اسم تاني، أو امسح الباركود بالكاميرا.',
      );
    }

    return ListView.separated(
      itemCount: _hits.length,
      separatorBuilder: (_, __) => const Divider(height: 1),
      itemBuilder: (_, index) {
        final hit = _hits[index];
        return ListTile(
          title: Text(hit.name),
          subtitle: Text(
            '${hit.code} · متاح ${formatQty(hit.availableQuantity)}',
            style: const TextStyle(fontSize: 11),
          ),
          trailing: Text(
            '${formatMoney(hit.sellingPrice)} ج.م.',
            style: const TextStyle(fontWeight: FontWeight.w700, color: CleverColors.brandGreen),
          ),
          onTap: () => _addHit(hit),
        );
      },
    );
  }

  /// كل الأصناف المتاحة للبيع — يتصفحها بإيده ويضغط على الصنف يضاف للسلة.
  Widget _buildBrowse() {
    if (_browseLoading) {
      return const Center(child: CircularProgressIndicator(color: CleverColors.brandGreen));
    }

    if (_browse.isEmpty) {
      return StateMessage(
        icon: Icons.inventory_2_outlined,
        message: 'مفيش أصناف ظاهرة دلوقتي.\nحدّث القائمة، أو ابحث بالاسم، أو امسح الباركود.',
        onRetry: _loadBrowse,
      );
    }

    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(14, 2, 14, 6),
          child: Row(
            children: [
              const Icon(Icons.inventory_2_outlined, size: 16, color: CleverColors.textMuted),
              const SizedBox(width: 6),
              Text(
                'كل الأصناف (${_browse.length})',
                style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: CleverColors.textMuted),
              ),
              const Spacer(),
              const Text(
                'اضغط على الصنف يضاف للسلة',
                style: TextStyle(fontSize: 11, color: CleverColors.textMuted),
              ),
            ],
          ),
        ),
        Expanded(
          child: RefreshIndicator(
            color: CleverColors.brandGreen,
            onRefresh: _loadBrowse,
            child: ListView.separated(
              itemCount: _browse.length,
              separatorBuilder: (_, __) => const Divider(height: 1),
              itemBuilder: (_, index) {
                final hit = _browse[index];
                return ListTile(
                  title: Text(hit.name),
                  subtitle: Text(
                    '${hit.code} · متاح ${formatQty(hit.availableQuantity)}',
                    style: const TextStyle(fontSize: 11),
                  ),
                  trailing: Text(
                    '${formatMoney(hit.sellingPrice)} ج.م.',
                    style: const TextStyle(fontWeight: FontWeight.w700, color: CleverColors.brandGreen),
                  ),
                  onTap: () => _addHit(hit),
                );
              },
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildCart() {
    if (_lines.isEmpty) {
      return const StateMessage(
        icon: Icons.shopping_cart_outlined,
        message: 'السلة فاضية.\nامسح باركود بالكاميرا أو ابحث بالاسم — والصنف بيتضاف بكمية 1.',
      );
    }

    return ListView.separated(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
      itemCount: _lines.length,
      separatorBuilder: (_, __) => const SizedBox(height: 8),
      itemBuilder: (_, index) {
        final line = _lines[index];
        return CleverCard(
          padding: const EdgeInsets.all(12),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(line.itemName,
                            style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14)),
                        Text(
                          '${formatMoney(line.unitPrice)} ج.م. / ${line.unitName}'
                          '${line.cataloguePrice > line.unitPrice ? ' (الأصلي ${formatMoney(line.cataloguePrice)})' : ''}',
                          style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                        ),
                      ],
                    ),
                  ),
                  IconButton(
                    tooltip: 'حذف',
                    icon: const Icon(Icons.delete_outline, size: 20, color: CleverColors.danger),
                    onPressed: () => _removeLine(line),
                  ),
                ],
              ),
              const SizedBox(height: 6),
              Row(
                children: [
                  _qtyButton(Icons.remove, () => _stepQuantity(line, -_lineStep(line))),
                  Container(
                    width: 52,
                    alignment: Alignment.center,
                    child: Text(
                      formatQty(line.quantity),
                      style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800),
                    ),
                  ),
                  _qtyButton(Icons.add, () => _stepQuantity(line, _lineStep(line))),
                  const Spacer(),
                  TextButton(
                    onPressed: () => _editLine(line),
                    child: const Text('تعديل'),
                  ),
                  Text(
                    '${formatMoney(line.lineTotal)} ج.م.',
                    style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w800),
                  ),
                ],
              ),
            ],
          ),
        );
      },
    );
  }

  Widget _qtyButton(IconData icon, VoidCallback onTap) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(kRadiusXs),
      child: Container(
        width: 34,
        height: 34,
        decoration: BoxDecoration(
          color: CleverColors.brandGreenSoft,
          borderRadius: BorderRadius.circular(kRadiusXs),
        ),
        child: Icon(icon, size: 18, color: CleverColors.brandGreen),
      ),
    );
  }

  Widget _buildFooter() {
    return Container(
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 12),
      decoration: const BoxDecoration(
        color: Colors.white,
        border: Border(top: BorderSide(color: CleverColors.line)),
      ),
      child: SafeArea(
        top: false,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (widget.state.isManagerOrAdmin) ...[
              InkWell(
                onTap: _openShifts.isEmpty ? null : _pickShift,
                borderRadius: BorderRadius.circular(8),
                child: Padding(
                  padding: const EdgeInsets.only(bottom: 6),
                  child: Row(
                    children: [
                      const Icon(Icons.badge_outlined, size: 16, color: CleverColors.textMuted),
                      const SizedBox(width: 6),
                      Expanded(
                        child: Text(
                          _selectedShift == null
                              ? 'مفيش وردية مفتوحة — بتتفتح من البرنامج على الكمبيوتر'
                              : 'البيع على وردية: ${_selectedShift!.cashierName}',
                          style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                      if (_openShifts.length > 1)
                        const Text(
                          'تغيير',
                          style: TextStyle(
                            fontSize: 12,
                            color: CleverColors.brandGreen,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                    ],
                  ),
                ),
              ),
            ],
            Row(
              children: [
                Expanded(
                  child: Text(
                    '${_lines.length} صنف · الإجمالي',
                    style: const TextStyle(color: CleverColors.textMuted, fontSize: 12),
                  ),
                ),
                Text(
                  '${formatMoney(_subTotal)} ج.م.',
                  style: const TextStyle(
                      fontSize: 20, fontWeight: FontWeight.w800, color: CleverColors.brandGreen),
                ),
              ],
            ),
            if (_discountGiven > 0)
              Row(
                children: [
                  Expanded(
                    child: Text(
                      'الخصم ${formatMoney(_discountGiven)} من أصل مسموح ${formatMoney(_discountCeiling)}',
                      style: const TextStyle(fontSize: 11, color: CleverColors.brandOrangeHover),
                    ),
                  ),
                ],
              ),
            const SizedBox(height: 8),
            FilledButton(
              onPressed: (_lines.isEmpty || _busy) ? null : _openPayment,
              child: Text(_busy ? 'جارٍ الحفظ…' : 'متابعة للدفع'),
            ),
          ],
        ),
      ),
    );
  }
}



