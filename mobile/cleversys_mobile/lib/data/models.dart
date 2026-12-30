import 'dart:convert';

/// أشكال البيانات اللي بترجع من CleverSys.Api — نفس أسماء الـ JSON بالحرف.

double _d(dynamic v) {
  if (v == null) return 0;
  if (v is num) return v.toDouble();
  return double.tryParse(v.toString()) ?? 0;
}

DateTime? _dt(dynamic v) {
  if (v == null) return null;
  return DateTime.tryParse(v.toString());
}

String _s(dynamic v) => v == null ? '' : v.toString();

class TopSeller {
  TopSeller({required this.itemName, required this.quantity, required this.revenue});

  final String itemName;
  final double quantity;
  final double revenue;

  factory TopSeller.fromJson(Map<String, dynamic> j) => TopSeller(
        itemName: _s(j['itemName']),
        quantity: _d(j['quantity']),
        revenue: _d(j['revenue']),
      );
}

class Dashboard {
  Dashboard({
    required this.salesCountToday,
    required this.salesTotalToday,
    required this.salesCountMonth,
    required this.salesTotalMonth,
    required this.returnsTotalMonth,
    required this.expensesToday,
    required this.expensesMonth,
    required this.purchasesMonth,
    required this.outstandingReceivables,
    required this.outstandingPayables,
    required this.lowStockItemCount,
    required this.topSellers,
  });

  final int salesCountToday;
  final double salesTotalToday;
  final int salesCountMonth;
  final double salesTotalMonth;
  final double returnsTotalMonth;
  final double expensesToday;
  final double expensesMonth;
  final double purchasesMonth;
  final double outstandingReceivables;
  final double outstandingPayables;
  final int lowStockItemCount;
  final List<TopSeller> topSellers;

  factory Dashboard.fromJson(Map<String, dynamic> j) => Dashboard(
        salesCountToday: (j['salesCountToday'] as num?)?.toInt() ?? 0,
        salesTotalToday: _d(j['salesTotalToday']),
        salesCountMonth: (j['salesCountMonth'] as num?)?.toInt() ?? 0,
        salesTotalMonth: _d(j['salesTotalMonth']),
        returnsTotalMonth: _d(j['returnsTotalMonth']),
        expensesToday: _d(j['expensesToday']),
        expensesMonth: _d(j['expensesMonth']),
        purchasesMonth: _d(j['purchasesMonth']),
        outstandingReceivables: _d(j['outstandingReceivables']),
        outstandingPayables: _d(j['outstandingPayables']),
        lowStockItemCount: (j['lowStockItemCount'] as num?)?.toInt() ?? 0,
        topSellers: ((j['topSellers'] as List?) ?? const [])
            .map((e) => TopSeller.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

class LowStockItem {
  LowStockItem({
    required this.itemId,
    required this.code,
    required this.name,
    required this.unitName,
    required this.quantity,
    required this.dangerQuantity,
    required this.sellingPrice,
    required this.status,
  });

  final String itemId;
  final String code;
  final String name;
  final String unitName;
  final double quantity;
  final double dangerQuantity;
  final double sellingPrice;

  /// out = خلص، low = تحت حد الخطر
  final String status;

  bool get isOut => status == 'out';

  factory LowStockItem.fromJson(Map<String, dynamic> j) => LowStockItem(
        itemId: _s(j['itemId']),
        code: _s(j['code']),
        name: _s(j['name']),
        unitName: _s(j['unitName']),
        quantity: _d(j['quantity']),
        dangerQuantity: _d(j['dangerQuantity']),
        sellingPrice: _d(j['sellingPrice']),
        status: _s(j['status']),
      );
}

class CustomerDebt {
  CustomerDebt({
    required this.customerId,
    required this.code,
    required this.name,
    required this.mobile,
    required this.balance,
    required this.creditLimit,
    required this.overCreditLimit,
    required this.lastInvoiceDate,
  });

  final String customerId;
  final String code;
  final String name;
  final String mobile;
  final double balance;
  final double creditLimit;
  final bool overCreditLimit;
  final DateTime? lastInvoiceDate;

  factory CustomerDebt.fromJson(Map<String, dynamic> j) => CustomerDebt(
        customerId: _s(j['customerId']),
        code: _s(j['code']),
        name: _s(j['name']),
        mobile: _s(j['mobile']),
        balance: _d(j['balance']),
        creditLimit: _d(j['creditLimit']),
        overCreditLimit: j['overCreditLimit'] == true,
        lastInvoiceDate: _dt(j['lastInvoiceDate']),
      );
}

class CustomerInvoiceRow {
  CustomerInvoiceRow({
    required this.invoiceId,
    required this.number,
    required this.invoiceDate,
    required this.total,
    required this.paidAmount,
    required this.remainingAmount,
    required this.status,
    required this.paymentType,
  });

  final String invoiceId;
  final String number;
  final DateTime? invoiceDate;
  final double total;
  final double paidAmount;
  final double remainingAmount;
  final String status;
  final String paymentType;

  factory CustomerInvoiceRow.fromJson(Map<String, dynamic> j) => CustomerInvoiceRow(
        invoiceId: _s(j['invoiceId']),
        number: _s(j['number']),
        invoiceDate: _dt(j['invoiceDate']),
        total: _d(j['total']),
        paidAmount: _d(j['paidAmount']),
        remainingAmount: _d(j['remainingAmount']),
        status: _s(j['status']),
        paymentType: _s(j['paymentType']),
      );
}

class CustomerPaymentRow {
  CustomerPaymentRow({
    required this.paymentId,
    required this.number,
    required this.paymentDate,
    required this.amount,
    required this.method,
    required this.status,
  });

  final String paymentId;
  final String number;
  final DateTime? paymentDate;
  final double amount;
  final String method;
  final String status;

  factory CustomerPaymentRow.fromJson(Map<String, dynamic> j) => CustomerPaymentRow(
        paymentId: _s(j['paymentId']),
        number: _s(j['number']),
        paymentDate: _dt(j['paymentDate']),
        amount: _d(j['amount']),
        method: _s(j['method']),
        status: _s(j['status']),
      );
}

class CustomerSummary {
  CustomerSummary({
    required this.customerId,
    required this.code,
    required this.companyName,
    required this.name,
    required this.customerType,
    required this.mobile,
    required this.phone,
    required this.address,
    required this.city,
    required this.balance,
    required this.creditLimit,
    required this.overCreditLimit,
    required this.isActive,
    required this.recentInvoices,
    required this.recentPayments,
  });

  final String customerId;
  final String code;
  final String companyName;
  final String name;
  final String customerType;
  final String mobile;
  final String phone;
  final String address;
  final String city;
  final double balance;
  final double creditLimit;
  final bool overCreditLimit;
  final bool isActive;
  final List<CustomerInvoiceRow> recentInvoices;
  final List<CustomerPaymentRow> recentPayments;

  factory CustomerSummary.fromJson(Map<String, dynamic> j) => CustomerSummary(
        customerId: _s(j['customerId']),
        code: _s(j['code']),
        companyName: _s(j['companyName']),
        name: _s(j['name']),
        customerType: _s(j['customerType']),
        mobile: _s(j['mobile']),
        phone: _s(j['phone']),
        address: _s(j['address']),
        city: _s(j['city']),
        balance: _d(j['balance']),
        creditLimit: _d(j['creditLimit']),
        overCreditLimit: j['overCreditLimit'] == true,
        isActive: j['isActive'] != false,
        recentInvoices: ((j['recentInvoices'] as List?) ?? const [])
            .map((e) => CustomerInvoiceRow.fromJson(e as Map<String, dynamic>))
            .toList(),
        recentPayments: ((j['recentPayments'] as List?) ?? const [])
            .map((e) => CustomerPaymentRow.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

class ItemStockRow {
  ItemStockRow({
    required this.warehouseName,
    required this.quantity,
    required this.availableQuantity,
    required this.dangerQuantity,
  });

  final String warehouseName;
  final double quantity;
  final double availableQuantity;
  final double dangerQuantity;

  factory ItemStockRow.fromJson(Map<String, dynamic> j) => ItemStockRow(
        warehouseName: _s(j['warehouseName']),
        quantity: _d(j['quantity']),
        availableQuantity: _d(j['availableQuantity']),
        dangerQuantity: _d(j['dangerQuantity']),
      );
}

class ItemDetails {
  ItemDetails({
    required this.itemId,
    required this.code,
    required this.name,
    required this.unitName,
    required this.sellingPrice,
    required this.finalSellingPrice,
    required this.quantity,
    required this.dangerQuantity,
    required this.isActive,
    required this.expiryDate,
    required this.stocks,
  });

  final String itemId;
  final String code;
  final String name;
  final String unitName;
  final double sellingPrice;
  final double? finalSellingPrice;
  final double quantity;
  final double dangerQuantity;
  final bool isActive;
  final DateTime? expiryDate;
  final List<ItemStockRow> stocks;

  factory ItemDetails.fromJson(Map<String, dynamic> j) => ItemDetails(
        itemId: _s(j['itemId']),
        code: _s(j['code']),
        name: _s(j['name']),
        unitName: _s(j['unitName']),
        sellingPrice: _d(j['sellingPrice']),
        finalSellingPrice: j['finalSellingPrice'] == null ? null : _d(j['finalSellingPrice']),
        quantity: _d(j['quantity']),
        dangerQuantity: _d(j['dangerQuantity']),
        isActive: j['isActive'] != false,
        expiryDate: _dt(j['expiryDate']),
        stocks: ((j['stocks'] as List?) ?? const [])
            .map((e) => ItemStockRow.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

class SyncItem {
  SyncItem({
    required this.id,
    required this.code,
    required this.name,
    required this.unitName,
    required this.sellingPrice,
    required this.quantity,
    required this.dangerQuantity,
    required this.isActive,
    required this.isDeleted,
    required this.updatedAt,
  });

  final String id;
  final String code;
  final String name;
  final String unitName;
  final double sellingPrice;
  final double quantity;
  final double dangerQuantity;
  final bool isActive;
  final bool isDeleted;
  final String updatedAt;

  factory SyncItem.fromJson(Map<String, dynamic> j) => SyncItem(
        id: _s(j['id']),
        code: _s(j['code']),
        name: _s(j['name']),
        unitName: _s(j['unitName']),
        sellingPrice: _d(j['sellingPrice']),
        quantity: _d(j['quantity']),
        dangerQuantity: _d(j['dangerQuantity']),
        isActive: j['isActive'] == true,
        isDeleted: j['isDeleted'] == true,
        updatedAt: _s(j['updatedAt']),
      );
}

class SyncCustomer {
  SyncCustomer({
    required this.id,
    required this.code,
    required this.name,
    required this.mobile,
    required this.creditLimit,
    required this.isActive,
    required this.isDeleted,
    required this.updatedAt,
  });

  final String id;
  final String code;
  final String name;
  final String mobile;
  final double creditLimit;
  final bool isActive;
  final bool isDeleted;
  final String updatedAt;

  factory SyncCustomer.fromJson(Map<String, dynamic> j) => SyncCustomer(
        id: _s(j['id']),
        code: _s(j['code']),
        name: _s(j['name']),
        mobile: _s(j['mobile']),
        creditLimit: _d(j['creditLimit']),
        isActive: j['isActive'] == true,
        isDeleted: j['isDeleted'] == true,
        updatedAt: _s(j['updatedAt']),
      );
}

class SyncSnapshot {
  SyncSnapshot({
    required this.serverTimeUtc,
    required this.items,
    required this.customers,
    required this.suppliers,
  });

  final String serverTimeUtc;
  final List<SyncItem> items;
  final List<SyncCustomer> customers;
  final List<SyncSupplier> suppliers;

  factory SyncSnapshot.fromJson(Map<String, dynamic> j) => SyncSnapshot(
        serverTimeUtc: _s(j['serverTimeUtc']),
        items: ((j['items'] as List?) ?? const [])
            .map((e) => SyncItem.fromJson(e as Map<String, dynamic>))
            .toList(),
        customers: ((j['customers'] as List?) ?? const [])
            .map((e) => SyncCustomer.fromJson(e as Map<String, dynamic>))
            .toList(),
        suppliers: ((j['suppliers'] as List?) ?? const [])
            .map((e) => SyncSupplier.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

/// موظف في شاشة الدخول — الاسم والدور بس (مفيش اسم مستخدم ولا أي بيانات تانية).
class LoginUser {
  LoginUser({
    required this.id,
    required this.displayName,
    required this.role,
    required this.roleLabel,
  });

  final String id;
  final String displayName;
  final String role;
  final String roleLabel;

  bool get isCashier => role == 'Cashier';

  factory LoginUser.fromJson(Map<String, dynamic> j) => LoginUser(
        id: _s(j['id']),
        displayName: _s(j['displayName']),
        role: _s(j['role']),
        roleLabel: _s(j['roleLabel']),
      );
}

/// وردية الكاشير زي ما بترجع من الخدمة — الحالة كنص (open / closed).
class ShiftInfo {
  ShiftInfo({
    required this.id,
    this.userId,
    required this.cashierName,
    required this.openedAt,
    required this.openingBalance,
    required this.closedAt,
    required this.expectedCash,
    required this.countedCash,
    required this.difference,
    required this.status,
    required this.statusLabel,
    required this.notes,
  });

  final String id;

  /// صاحب الوردية (لو الخدمة على الكمبيوتر بعتته) — بنقارنه بمعرّف اللي داخل
  /// عشان نتأكد إن الوردية المفتوحة دي بتاعته هو، مش بتاعة حد تاني.
  final String? userId;
  final String cashierName;
  final DateTime? openedAt;
  final double openingBalance;
  final DateTime? closedAt;
  final double expectedCash;
  final double? countedCash;
  final double? difference;
  final String status;
  final String statusLabel;
  final String? notes;

  bool get isOpen => status == 'open';

  factory ShiftInfo.fromJson(Map<String, dynamic> j) => ShiftInfo(
        id: _s(j['id']),
        userId: j['userId'] == null ? null : _s(j['userId']),
        cashierName: _s(j['cashierName']),
        openedAt: _dt(j['openedAt']),
        openingBalance: _d(j['openingBalance']),
        closedAt: _dt(j['closedAt']),
        expectedCash: _d(j['expectedCash']),
        countedCash: j['countedCash'] == null ? null : _d(j['countedCash']),
        difference: j['difference'] == null ? null : _d(j['difference']),
        status: _s(j['status']),
        statusLabel: _s(j['statusLabel']),
        notes: j['notes'] == null ? null : _s(j['notes']),
      );
}

/// ملخص الإقفال قبل التأكيد: المتوقع في الخزنة، الوارد، والصادر.
class ShiftSummary {
  ShiftSummary({
    required this.shiftId,
    required this.cashierName,
    required this.openedAt,
    required this.openingBalance,
    required this.expectedCash,
    required this.inTotal,
    required this.outTotal,
    required this.movementCount,
  });

  final String shiftId;
  final String cashierName;
  final DateTime? openedAt;
  final double openingBalance;
  final double expectedCash;
  final double inTotal;
  final double outTotal;
  final int movementCount;

  factory ShiftSummary.fromJson(Map<String, dynamic> j) => ShiftSummary(
        shiftId: _s(j['shiftId']),
        cashierName: _s(j['cashierName']),
        openedAt: _dt(j['openedAt']),
        openingBalance: _d(j['openingBalance']),
        expectedCash: _d(j['expectedCash']),
        inTotal: _d(j['inTotal']),
        outTotal: _d(j['outTotal']),
        movementCount: ((j['rows'] as List?) ?? const []).length,
      );
}

class PartyPickerItem {
  PartyPickerItem({
    required this.id,
    required this.code,
    required this.name,
    required this.companyName,
    required this.mobile,
    required this.balance,
  });

  final String id;
  final String code;
  final String name;
  final String companyName;
  final String mobile;
  final double balance;

  String get displayName => companyName.isEmpty ? name : companyName;

  factory PartyPickerItem.fromJson(Map<String, dynamic> j) => PartyPickerItem(
        id: _s(j['id']),
        code: _s(j['code']),
        name: _s(j['name']),
        companyName: _s(j['companyName']),
        mobile: _s(j['mobile']),
        balance: _d(j['balance']),
      );
}

/// رد ترحيل سند على جهاز المحل.
class VoucherResult {
  VoucherResult({
    required this.id,
    required this.number,
    required this.amount,
    required this.kind,
    required this.alreadyProcessed,
    required this.postedAtUtc,
    required this.createdBy,
  });

  final String id;
  final String number;
  final double amount;
  final String kind;
  final bool alreadyProcessed;
  final String postedAtUtc;
  final String createdBy;

  factory VoucherResult.fromJson(Map<String, dynamic> j) => VoucherResult(
        id: _s(j['id']),
        number: _s(j['number']),
        amount: _d(j['amount']),
        kind: _s(j['kind']),
        alreadyProcessed: j['alreadyProcessed'] == true,
        postedAtUtc: _s(j['postedAtUtc']),
        createdBy: _s(j['createdBy']),
      );
}

/// سند في طابور الموبايل — بيترحّل أول ما الاتصال يرجع.
class QueuedVoucher {
  QueuedVoucher({
    required this.clientRequestId,
    required this.kind,
    required this.partyId,
    required this.partyName,
    required this.amount,
    required this.method,
    required this.notes,
    required this.createdAt,
    required this.status,
    required this.serverNumber,
    required this.error,
    required this.postedAtUtc,
    required this.createdBy,
  });

  final String clientRequestId;

  /// receipt = سند قبض، payment = سند صرف
  final String kind;
  final String partyId;
  final String partyName;
  final double amount;
  final String method;
  final String notes;
  final DateTime createdAt;

  /// pending | sent | failed
  final String status;
  final String serverNumber;
  final String error;
  final String postedAtUtc;
  final String createdBy;

  bool get isPending => status == 'pending';
  bool get isFailed => status == 'failed';
  bool get isSent => status == 'sent';
  bool get isReceipt => kind == 'receipt';

  QueuedVoucher copyWith({String? status, String? serverNumber, String? error, String? postedAtUtc, String? createdBy}) =>
      QueuedVoucher(
        clientRequestId: clientRequestId,
        kind: kind,
        partyId: partyId,
        partyName: partyName,
        amount: amount,
        method: method,
        notes: notes,
        createdAt: createdAt,
        status: status ?? this.status,
        serverNumber: serverNumber ?? this.serverNumber,
        error: error ?? this.error,
        postedAtUtc: postedAtUtc ?? this.postedAtUtc,
        createdBy: createdBy ?? this.createdBy,
      );

  Map<String, Object?> toRow() => <String, Object?>{
        'client_request_id': clientRequestId,
        'kind': kind,
        'party_id': partyId,
        'party_name': partyName,
        'amount': amount,
        'method': method,
        'notes': notes,
        'created_at': createdAt.toUtc().toIso8601String(),
        'status': status,
        'server_number': serverNumber,
        'error': error,
        'posted_at_utc': postedAtUtc,
        'created_by': createdBy,
      };

  static QueuedVoucher fromRow(Map<String, Object?> row) => QueuedVoucher(
        clientRequestId: '${row['client_request_id']}',
        kind: '${row['kind']}',
        partyId: '${row['party_id']}',
        partyName: '${row['party_name']}',
        amount: (row['amount'] as num?)?.toDouble() ?? 0,
        method: '${row['method']}',
        notes: '${row['notes'] ?? ''}',
        createdAt: DateTime.tryParse('${row['created_at']}')?.toLocal() ?? DateTime.now(),
        status: '${row['status']}',
        serverNumber: '${row['server_number'] ?? ''}',
        error: '${row['error'] ?? ''}',
        postedAtUtc: '${row['posted_at_utc'] ?? ''}',
        createdBy: '${row['created_by'] ?? ''}',
      );
}

class SyncSupplier {
  SyncSupplier({
    required this.id,
    required this.code,
    required this.name,
    required this.mobile,
    required this.creditLimit,
    required this.isActive,
    required this.isDeleted,
    required this.updatedAt,
  });

  final String id;
  final String code;
  final String name;
  final String mobile;
  final double creditLimit;
  final bool isActive;
  final bool isDeleted;
  final String updatedAt;

  factory SyncSupplier.fromJson(Map<String, dynamic> j) => SyncSupplier(
        id: _s(j['id']),
        code: _s(j['code']),
        name: _s(j['name']),
        mobile: _s(j['mobile']),
        creditLimit: _d(j['creditLimit']),
        isActive: j['isActive'] == true,
        isDeleted: j['isDeleted'] == true,
        updatedAt: _s(j['updatedAt']),
      );
}

// ── شاشة البيع (نقطة البيع) ──────────────────────────────────────────────
// نفس أسماء JSON اللي بترجع من نقاط /api/sale — من غير أي حساب أسعار هنا:
// السعر بتيجي من السيرفر، والتطبيق بيعرضها ويجمعها بس.

/// مخزن ممكن الكاشير يبيع منه.
class SaleWarehouse {
  SaleWarehouse({required this.id, required this.name});

  final String id;
  final String name;

  factory SaleWarehouse.fromJson(Map<String, dynamic> j) =>
      SaleWarehouse(id: _s(j['id']), name: _s(j['name']));
}

/// سياق شاشة البيع: المخازن، نسبة الخصم المسموحة، وهل اللي داخل مدير.
class SaleContext {
  SaleContext({
    required this.warehouses,
    required this.defaultWarehouseId,
    required this.cashierDiscountPercent,
    required this.canApproveDiscount,
    required this.cashierName,
    required this.role,
  });

  final List<SaleWarehouse> warehouses;
  final String? defaultWarehouseId;
  final double cashierDiscountPercent;
  final bool canApproveDiscount;
  final String cashierName;
  final String role;

  factory SaleContext.fromJson(Map<String, dynamic> j) => SaleContext(
        warehouses: ((j['warehouses'] as List?) ?? const [])
            .map((e) => SaleWarehouse.fromJson(e as Map<String, dynamic>))
            .toList(),
        defaultWarehouseId: j['defaultWarehouseId'] == null ? null : _s(j['defaultWarehouseId']),
        cashierDiscountPercent: _d(j['cashierDiscountPercent']),
        canApproveDiscount: j['canApproveDiscount'] == true,
        cashierName: _s(j['cashierName']),
        role: _s(j['role']),
      );
}

/// نتيجة بحث سريع في أصناف البيع.
class SaleItemHit {
  SaleItemHit({
    required this.id,
    required this.code,
    required this.name,
    required this.sellingPrice,
    required this.availableQuantity,
    required this.isWeighed,
  });

  final String id;
  final String code;
  final String name;
  final double sellingPrice;
  final double availableQuantity;
  final bool isWeighed;

  factory SaleItemHit.fromJson(Map<String, dynamic> j) => SaleItemHit(
        id: _s(j['id']),
        code: _s(j['code']),
        name: _s(j['name']),
        sellingPrice: _d(j['sellingPrice']),
        availableQuantity: _d(j['availableQuantity']),
        isWeighed: j['isWeighed'] == true,
      );
}

/// وحدة بيع للصنف (قطعة / كرتونة / كيلو).
class SaleUnit {
  SaleUnit({
    required this.id,
    required this.name,
    required this.conversionFactor,
    required this.sellingPrice,
    this.wholesalePrice,
    this.measurementKind = 'count',
  });

  final String id;
  final String name;
  final double conversionFactor;
  final double sellingPrice;

  /// سعر الجملة للوحدة — null معناه إن الجملة بتاخد سعر التجزئة.
  final double? wholesalePrice;

  /// نوع القياس: وزن (كجم) / طول (متر) / عدد — بييجي من السيرفر.
  final String measurementKind;

  /// السعر الفعلي حسب نوع العميل (نفس قاعدة السيرفر).
  double priceFor({required bool wholesale}) =>
      wholesale && wholesalePrice != null ? wholesalePrice! : sellingPrice;

  factory SaleUnit.fromJson(Map<String, dynamic> j) => SaleUnit(
        id: _s(j['id']),
        name: _s(j['name']),
        conversionFactor: _d(j['conversionFactor']),
        sellingPrice: _d(j['sellingPrice']),
        wholesalePrice: j['wholesalePrice'] == null ? null : _d(j['wholesalePrice']),
        measurementKind: saleMeasurementKind(
          _s(j['name']),
          isWeighed: j['measurementKind'] == 'weight',
        ),
      );
}

/// صنف جاهز للإضافة للسلة: السعر والمتاح والوحدات.
class SaleItemDetails {
  SaleItemDetails({
    required this.id,
    required this.code,
    required this.name,
    required this.isActive,
    required this.unitName,
    required this.sellingPrice,
    required this.availableQuantity,
    required this.units,
    required this.expiryDate,
    this.isWeighed = false,
    this.measurementKind = 'count',
  });

  final String id;
  final String code;
  final String name;
  final bool isActive;
  final String unitName;
  final double sellingPrice;
  final double availableQuantity;
  final List<SaleUnit> units;
  final DateTime? expiryDate;

  /// الصنف بيتوزن على الميزان (بيتباع بالكيلو).
  final bool isWeighed;

  /// نوع القياس الأساسي للصنف: وزن / طول / عدد.
  final String measurementKind;

  /// الوحدة الأساسية (معامل تحويل 1) — اللي التطبيق بيضيف بيها افتراضيًا.
  SaleUnit? get baseUnit {
    if (units.isEmpty) return null;
    for (final u in units) {
      if (u.conversionFactor == 1) return u;
    }
    return units.first;
  }

  factory SaleItemDetails.fromJson(Map<String, dynamic> j) => SaleItemDetails(
        id: _s(j['id']),
        code: _s(j['code']),
        name: _s(j['name']),
        isActive: j['isActive'] != false,
        unitName: _s(j['unitName']),
        sellingPrice: _d(j['sellingPrice']),
        availableQuantity: _d(j['availableQuantity']),
        isWeighed: j['isWeighed'] == true,
        measurementKind: saleMeasurementKind(
          _s(j['unitName']),
          isWeighed: j['isWeighed'] == true || j['measurementKind'] == 'weight',
        ),
        units: ((j['units'] as List?) ?? const [])
            .map((e) => SaleUnit.fromJson(e as Map<String, dynamic>))
            .toList(),
        expiryDate: _dt(j['expiryDate']),
      );
}

/// رد الباركود: الصنف + الوحدة اللي الباركود بيخصها + النوع لو مربوط بنوع.
class SaleBarcodeHit {
  SaleBarcodeHit({
    required this.item,
    required this.itemUnitId,
    required this.variantDescription,
    required this.unitPriceOverride,
    required this.quantityOverride,
  });

  final SaleItemDetails item;
  final String? itemUnitId;
  final String? variantDescription;
  final double? unitPriceOverride;
  final double? quantityOverride;

  factory SaleBarcodeHit.fromJson(Map<String, dynamic> j) => SaleBarcodeHit(
        item: SaleItemDetails.fromJson((j['item'] as Map).cast<String, dynamic>()),
        itemUnitId: j['itemUnitId'] == null ? null : _s(j['itemUnitId']),
        variantDescription:
            j['variantDescription'] == null ? null : _s(j['variantDescription']),
        unitPriceOverride: j['unitPriceOverride'] == null ? null : _d(j['unitPriceOverride']),
        quantityOverride: j['quantityOverride'] == null ? null : _d(j['quantityOverride']),
      );
}

/// عميل البيع الآجل: الرصيد وحد الائتمان عشان التطبيق ينبّه.
class SaleCustomer {
  SaleCustomer({
    required this.id,
    required this.code,
    required this.name,
    required this.companyName,
    required this.mobile,
    required this.balance,
    required this.creditLimit,
    required this.isActive,
    this.customerType = '',
  });

  final String id;
  final String code;
  final String name;
  final String companyName;
  final String mobile;
  final double balance;
  final double creditLimit;
  final bool isActive;

  /// نوع العميل زي ما السيرفر بيرجّعه: Retail / Wholesale / Distributor / Company / Other.
  final String customerType;

  /// عميل جملة: بياخد سعر الجملة لو الوحدة لها سعر جملة.
  bool get isWholesale => customerType.isNotEmpty && customerType.toLowerCase() != 'retail';

  /// الرصيد الحالي + الفاتورة الجديدة عدّى حد الائتمان.
  bool exceedsLimit(double invoiceTotal) => creditLimit > 0 && balance + invoiceTotal > creditLimit;

  String get displayName => companyName.isNotEmpty ? '$companyName — $name' : name;

  factory SaleCustomer.fromJson(Map<String, dynamic> j) => SaleCustomer(
        id: _s(j['id']),
        code: _s(j['code']),
        name: _s(j['name']),
        companyName: _s(j['companyName']),
        mobile: _s(j['mobile']),
        balance: _d(j['balance']),
        creditLimit: _d(j['creditLimit']),
        isActive: j['isActive'] != false,
        customerType: _s(j['customerType']),
      );
}

/// نتيجة فتح ملف عميل آجل من الموبايل: العميل، وهل كان مسجّل قبل كده بنفس الموبايل.
class CreatedSaleCustomer {
  CreatedSaleCustomer({required this.customer, required this.existing});

  final SaleCustomer customer;

  /// true معناها إن السيرفر لقى ملف بنفس الموبايل ورجّعه بدل ما يفتح ملف مكرر.
  final bool existing;

  factory CreatedSaleCustomer.fromJson(Map<String, dynamic> j) => CreatedSaleCustomer(
        customer: SaleCustomer.fromJson((j['customer'] as Map).cast<String, dynamic>()),
        existing: j['existing'] == true,
      );
}

/// بند في تذكرة البيع — بيتخزن على الموبايل كجزء من التذكرة (أوفلاين).
class SaleDraftLine {
  SaleDraftLine({
    required this.itemId,
    required this.itemUnitId,
    required this.itemName,
    required this.unitName,
    required this.quantity,
    required this.unitPrice,
    required this.cataloguePrice,
    this.scannedBarcode,
    this.variantDescription,
  });

  final String itemId;
  final String itemUnitId;
  final String itemName;
  final String unitName;
  final double quantity;

  /// السعر اللي الكاشير باع بيه (بعد أي تخفيض).
  final double unitPrice;

  /// سعر الصنف الأصلي من السيرفر — بيه بنحسب الخصم اللي اتعمل.
  final double cataloguePrice;
  final String? scannedBarcode;
  final String? variantDescription;

  double get lineTotal => unitPrice * quantity;

  double get lineDiscount {
    final diff = (cataloguePrice - unitPrice) * quantity;
    return diff > 0 ? diff : 0;
  }

  SaleDraftLine copyWith({double? quantity, double? unitPrice, String? itemUnitId, String? unitName}) =>
      SaleDraftLine(
        itemId: itemId,
        itemUnitId: itemUnitId ?? this.itemUnitId,
        itemName: itemName,
        unitName: unitName ?? this.unitName,
        quantity: quantity ?? this.quantity,
        unitPrice: unitPrice ?? this.unitPrice,
        cataloguePrice: cataloguePrice,
        scannedBarcode: scannedBarcode,
        variantDescription: variantDescription,
      );

  Map<String, dynamic> toApiJson() => {
        'itemId': itemId,
        'itemUnitId': itemUnitId,
        'quantity': quantity,
        'unitPrice': unitPrice,
        if (scannedBarcode != null) 'scannedBarcode': scannedBarcode,
        if (variantDescription != null) 'variantDescription': variantDescription,
      };

  Map<String, dynamic> toJson() => {
        'itemId': itemId,
        'itemUnitId': itemUnitId,
        'itemName': itemName,
        'unitName': unitName,
        'quantity': quantity,
        'unitPrice': unitPrice,
        'cataloguePrice': cataloguePrice,
        'scannedBarcode': scannedBarcode,
        'variantDescription': variantDescription,
      };

  factory SaleDraftLine.fromJson(Map<String, dynamic> j) => SaleDraftLine(
        itemId: _s(j['itemId']),
        itemUnitId: _s(j['itemUnitId']),
        itemName: _s(j['itemName']),
        unitName: _s(j['unitName']),
        quantity: _d(j['quantity']),
        unitPrice: _d(j['unitPrice']),
        cataloguePrice: _d(j['cataloguePrice']),
        scannedBarcode: j['scannedBarcode'] == null ? null : _s(j['scannedBarcode']),
        variantDescription:
            j['variantDescription'] == null ? null : _s(j['variantDescription']),
      );
}

/// تذكرة البيع كاملة — هي اللي بتتبعت للسيرفر وبتتخزن في طابور الأوفلاين.
class SaleDraft {
  SaleDraft({
    required this.clientRequestId,
    required this.warehouseId,
    required this.warehouseName,
    required this.paymentType,
    this.customerId,
    this.customerName,
    this.shiftId,
    this.paidAmount = 0,
    this.invoiceDiscount = 0,
    this.notes,
    required this.lines,
  });

  final String clientRequestId;
  final String warehouseId;
  final String warehouseName;

  /// cash أو credit.
  final String paymentType;
  final String? customerId;
  final String? customerName;

  /// الوردية اللي الفاتورة هتتسجل عليها — بتيجي من صاحب المحل/المدير بس،
  /// وغيرهم بتفضل فاضية والسيرفر بياخد ورديته المفتوحة.
  final String? shiftId;
  final double paidAmount;

  /// خصم على إجمالي الفاتورة (مش على بند) — بيتخصم بعد خصومات البنود.
  final double invoiceDiscount;
  final String? notes;
  final List<SaleDraftLine> lines;

  bool get isCash => paymentType == 'cash';

  double get subTotal => lines.fold(0, (sum, l) => sum + l.lineTotal);

  double get discountGiven => lines.fold(0, (sum, l) => sum + l.lineDiscount);

  double get catalogueTotal => lines.fold(0, (sum, l) => sum + l.cataloguePrice * l.quantity);

  /// الصافي بعد خصم البنود وخصم الفاتورة — ده اللي العميل بيدفعه.
  double get netTotal {
    final net = subTotal - invoiceDiscount;
    return net < 0 ? 0 : net;
  }

  /// إجمالي الخصم اللي بيتحسب على سقف الكاشير (بنود + فاتورة).
  double get totalDiscount => discountGiven + invoiceDiscount;

  double get paidNow => isCash ? netTotal : paidAmount;

  double get remaining => netTotal - paidNow;

  SaleDraft copyWith({
    List<SaleDraftLine>? lines,
    double? paidAmount,
    double? invoiceDiscount,
    String? notes,
    String? shiftId,
  }) =>
      SaleDraft(
        clientRequestId: clientRequestId,
        warehouseId: warehouseId,
        warehouseName: warehouseName,
        paymentType: paymentType,
        customerId: customerId,
        customerName: customerName,
        shiftId: shiftId ?? this.shiftId,
        paidAmount: paidAmount ?? this.paidAmount,
        invoiceDiscount: invoiceDiscount ?? this.invoiceDiscount,
        notes: notes ?? this.notes,
        lines: lines ?? this.lines,
      );

  Map<String, dynamic> toApiJson({
    String? managerUsername,
    String? managerPassword,
    bool allowExpiredLots = false,
  }) =>
      {
        'warehouseId': warehouseId,
        'paymentType': paymentType,
        'customerId': customerId,
        'paidAmount': paidNow,
        'notes': (notes == null || notes!.trim().isEmpty) ? null : notes!.trim(),
        'clientRequestId': clientRequestId,
        'shiftId': shiftId,
        'managerUsername': managerUsername,
        'managerPassword': managerPassword,
        'allowExpiredLots': allowExpiredLots,
        'invoiceDiscount': invoiceDiscount,
        'lines': lines.map((l) => l.toApiJson()).toList(),
      };

  Map<String, dynamic> toJson() => {
        'clientRequestId': clientRequestId,
        'warehouseId': warehouseId,
        'warehouseName': warehouseName,
        'paymentType': paymentType,
        'customerId': customerId,
        'customerName': customerName,
        'shiftId': shiftId,
        'paidAmount': paidAmount,
        'invoiceDiscount': invoiceDiscount,
        'notes': notes,
        'lines': lines.map((l) => l.toJson()).toList(),
      };

  factory SaleDraft.fromJson(Map<String, dynamic> j) => SaleDraft(
        clientRequestId: _s(j['clientRequestId']),
        warehouseId: _s(j['warehouseId']),
        warehouseName: _s(j['warehouseName']),
        paymentType: _s(j['paymentType']),
        customerId: j['customerId'] == null ? null : _s(j['customerId']),
        customerName: j['customerName'] == null ? null : _s(j['customerName']),
        shiftId: j['shiftId'] == null ? null : _s(j['shiftId']),
        paidAmount: _d(j['paidAmount']),
        invoiceDiscount: _d(j['invoiceDiscount']),
        notes: j['notes'] == null ? null : _s(j['notes']),
        lines: ((j['lines'] as List?) ?? const [])
            .map((e) => SaleDraftLine.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );
}

/// بند في إيصال البيع اللي بيرجع من السيرفر.
class SaleReceiptLine {
  SaleReceiptLine({
    required this.itemName,
    required this.unitName,
    required this.quantity,
    required this.unitPrice,
    required this.lineTotal,
  });

  final String itemName;
  final String unitName;
  final double quantity;
  final double unitPrice;
  final double lineTotal;

  factory SaleReceiptLine.fromJson(Map<String, dynamic> j) => SaleReceiptLine(
        itemName: _s(j['itemName']),
        unitName: _s(j['unitName']),
        quantity: _d(j['quantity']),
        unitPrice: _d(j['unitPrice']),
        lineTotal: _d(j['lineTotal']),
      );
}

/// إيصال البيع: أرقام الفاتورة زي ما اتسجلت في البرنامج.
class SaleReceipt {
  SaleReceipt({
    required this.id,
    required this.number,
    required this.invoiceDate,
    required this.paymentType,
    required this.customerName,
    required this.warehouseName,
    required this.subTotal,
    required this.total,
    required this.paidAmount,
    required this.remainingAmount,
    this.invoiceDiscount = 0,
    required this.discountGiven,
    required this.discountCeiling,
    required this.discountApprovedBy,
    required this.alreadyProcessed,
    required this.lines,
  });

  final String id;
  final String number;
  final DateTime? invoiceDate;
  final String paymentType;
  final String? customerName;
  final String warehouseName;
  final double subTotal;
  final double total;
  final double paidAmount;
  final double remainingAmount;

  /// الخصم اللي اتعمل على إجمالي الفاتورة (غير خصومات البنود).
  final double invoiceDiscount;
  final double discountGiven;
  final double discountCeiling;
  final String? discountApprovedBy;

  /// السيرفر لاقى فاتورة بنفس clientRequestId — يعني التذكرة دي اتحفظت قبل كده.
  final bool alreadyProcessed;
  final List<SaleReceiptLine> lines;

  bool get isCredit => paymentType == 'credit';

  factory SaleReceipt.fromJson(Map<String, dynamic> j) => SaleReceipt(
        id: _s(j['id']),
        number: _s(j['number']),
        invoiceDate: _dt(j['invoiceDate']),
        paymentType: _s(j['paymentType']),
        customerName: j['customerName'] == null ? null : _s(j['customerName']),
        warehouseName: _s(j['warehouseName']),
        subTotal: _d(j['subTotal']),
        total: _d(j['total']),
        paidAmount: _d(j['paidAmount']),
        remainingAmount: _d(j['remainingAmount']),
        invoiceDiscount: _d(j['invoiceDiscount']),
        discountGiven: _d(j['discountGiven']),
        discountCeiling: _d(j['discountCeiling']),
        discountApprovedBy:
            j['discountApprovedBy'] == null ? null : _s(j['discountApprovedBy']),
        alreadyProcessed: j['alreadyProcessed'] == true,
        lines: ((j['lines'] as List?) ?? const [])
            .map((e) => SaleReceiptLine.fromJson((e as Map<String, dynamic>)))
            .toList(),
      );

  Map<String, dynamic> toJson() => {
        'id': id,
        'number': number,
        'invoiceDate': invoiceDate?.toUtc().toIso8601String(),
        'paymentType': paymentType,
        'customerName': customerName,
        'warehouseName': warehouseName,
        'subTotal': subTotal,
        'total': total,
        'paidAmount': paidAmount,
        'remainingAmount': remainingAmount,
        'discountGiven': discountGiven,
        'discountCeiling': discountCeiling,
        'discountApprovedBy': discountApprovedBy,
        'alreadyProcessed': alreadyProcessed,
        'lines': lines
            .map((l) => {
                  'itemName': l.itemName,
                  'unitName': l.unitName,
                  'quantity': l.quantity,
                  'unitPrice': l.unitPrice,
                  'lineTotal': l.lineTotal,
                })
            .toList(),
      };
}

/// تذكرة مستنية في طابور الأوفلاين.
class PendingSale {
  PendingSale({
    required this.clientRequestId,
    required this.draft,
    required this.createdAt,
    required this.attempts,
    this.lastError,
  });

  final String clientRequestId;
  final SaleDraft draft;
  final DateTime createdAt;
  final int attempts;
  final String? lastError;

  factory PendingSale.fromRow(Map<String, Object?> row) => PendingSale(
        clientRequestId: '${row['client_request_id']}',
        draft: SaleDraft.fromJson(
            jsonDecode('${row['payload']}') as Map<String, dynamic>),
        createdAt: DateTime.tryParse('${row['created_at']}')?.toLocal() ?? DateTime.now(),
        attempts: (row['attempts'] as num?)?.toInt() ?? 0,
        lastError: row['last_error'] == null ? null : '${row['last_error']}',
      );
}


/// رصيد مورد: موجب = إحنا مدينين له، سالب = له عندنا.
class SupplierBalance {
  SupplierBalance({
    required this.supplierId,
    required this.code,
    required this.name,
    required this.companyName,
    required this.mobile,
    required this.balance,
    required this.isActive,
  });

  final String supplierId;
  final String code;
  final String name;
  final String companyName;
  final String mobile;
  final double balance;
  final bool isActive;

  factory SupplierBalance.fromJson(Map<String, dynamic> j) => SupplierBalance(
        supplierId: (j['id'] ?? '').toString(),
        code: (j['code'] ?? '').toString(),
        name: (j['name'] ?? '').toString(),
        companyName: (j['companyName'] ?? '').toString(),
        mobile: (j['mobile'] ?? '').toString(),
        balance: _d(j['balance']),
        isActive: j['isActive'] == true,
      );
}

/// سطر في كشف حساب مورد: مدين ليه (سند صرف)، دائن عليه (فاتورة مشتريات).
class SupplierStatementLine {
  SupplierStatementLine({
    required this.date,
    required this.reference,
    required this.description,
    required this.debit,
    required this.credit,
    required this.runningBalance,
  });

  final DateTime? date;
  final String reference;
  final String description;
  final double debit;
  final double credit;
  final double runningBalance;

  factory SupplierStatementLine.fromJson(Map<String, dynamic> j) => SupplierStatementLine(
        date: DateTime.tryParse((j['date'] ?? '').toString()),
        reference: (j['reference'] ?? '').toString(),
        description: (j['description'] ?? '').toString(),
        debit: _d(j['debit']),
        credit: _d(j['credit']),
        runningBalance: _d(j['runningBalance']),
      );
}

class SupplierStatement {
  SupplierStatement({
    required this.supplierId,
    required this.supplierName,
    required this.openingBalance,
    required this.lines,
    required this.closingBalance,
  });

  final String supplierId;
  final String supplierName;
  final double openingBalance;
  final List<SupplierStatementLine> lines;
  final double closingBalance;

  factory SupplierStatement.fromJson(Map<String, dynamic> j) => SupplierStatement(
        supplierId: (j['supplierId'] ?? '').toString(),
        supplierName: (j['supplierName'] ?? '').toString(),
        openingBalance: _d(j['openingBalance']),
        lines: ((j['lines'] as List?) ?? const [])
            .map((e) => SupplierStatementLine.fromJson(e as Map<String, dynamic>))
            .toList(),
        closingBalance: _d(j['closingBalance']),
      );
}

/// حركة نقدية في الخزنة.
class TreasuryRow {
  TreasuryRow({
    required this.postingDate,
    required this.reference,
    required this.description,
    required this.inAmount,
    required this.outAmount,
    required this.runningBalance,
  });

  final DateTime? postingDate;
  final String reference;
  final String description;
  final double inAmount;
  final double outAmount;
  final double runningBalance;

  factory TreasuryRow.fromJson(Map<String, dynamic> j) => TreasuryRow(
        postingDate: DateTime.tryParse((j['postingDate'] ?? '').toString()),
        reference: (j['reference'] ?? '').toString(),
        description: (j['description'] ?? '').toString(),
        inAmount: _d(j['inAmount']),
        outAmount: _d(j['outAmount']),
        runningBalance: _d(j['runningBalance']),
      );
}

class TreasuryReport {
  TreasuryReport({
    required this.openingBalance,
    required this.inTotal,
    required this.outTotal,
    required this.closingBalance,
    required this.rows,
  });

  final double openingBalance;
  final double inTotal;
  final double outTotal;
  final double closingBalance;
  final List<TreasuryRow> rows;

  factory TreasuryReport.fromJson(Map<String, dynamic> j) => TreasuryReport(
        openingBalance: _d(j['openingBalance']),
        inTotal: _d(j['inTotal']),
        outTotal: _d(j['outTotal']),
        closingBalance: _d(j['closingBalance']),
        rows: ((j['rows'] as List?) ?? const [])
            .map((e) => TreasuryRow.fromJson(e as Map<String, dynamic>))
            .toList(),
      );
}

/// جهاز داخل على النظام — صاحب المحل بيشوف الأجهزة ويقفل اللي مش عايزه.
class DeviceSession {
  DeviceSession({
    required this.id,
    required this.userName,
    required this.deviceName,
    required this.platform,
    required this.createdAt,
    required this.lastSeenAt,
    required this.isCurrent,
  });

  final String id;
  final String userName;
  final String deviceName;
  final String platform;
  final DateTime? createdAt;
  final DateTime? lastSeenAt;
  final bool isCurrent;

  factory DeviceSession.fromJson(Map<String, dynamic> j) => DeviceSession(
        id: (j['id'] ?? '').toString(),
        userName: (j['userName'] ?? '').toString(),
        deviceName: (j['deviceName'] ?? '').toString(),
        platform: (j['platform'] ?? '').toString(),
        createdAt: DateTime.tryParse((j['createdAtUtc'] ?? '').toString()),
        lastSeenAt: DateTime.tryParse((j['lastSeenAtUtc'] ?? '').toString()),
        isCurrent: j['isCurrent'] == true,
      );
}

/// مستند تسليم الوردية: أرقام الدرج كاملة اللي الموظف بيسلّم عليها.
class ShiftHandover {
  ShiftHandover({
    required this.shiftId,
    required this.cashierName,
    required this.openedAt,
    required this.closedAt,
    required this.status,
    required this.openingBalance,
    required this.salesCount,
    required this.salesTotal,
    required this.returnsTotal,
    required this.expensesTotal,
    required this.customerPaymentsTotal,
    required this.expectedCash,
    required this.countedCash,
    required this.difference,
    required this.differenceReason,
    required this.forceClosedBy,
  });

  final String shiftId;
  final String cashierName;
  final DateTime? openedAt;
  final DateTime? closedAt;
  final String status;
  final double openingBalance;
  final int salesCount;
  final double salesTotal;
  final double returnsTotal;
  final double expensesTotal;
  final double customerPaymentsTotal;
  final double expectedCash;
  final double? countedCash;
  final double? difference;
  final String? differenceReason;
  final String? forceClosedBy;

  /// السيرفر بيرجّع الحالة رقم (1 = مفتوحة، 2 = مقفولة) أو نص، فبنوحّدها هنا.
  bool get isClosed {
    final value = status.trim().toLowerCase();
    return value == '2' || value == 'closed';
  }

  factory ShiftHandover.fromJson(Map<String, dynamic> j) => ShiftHandover(
        shiftId: _s(j['shiftId']),
        cashierName: _s(j['cashierName']),
        openedAt: _dt(j['openedAt']),
        closedAt: _dt(j['closedAt']),
        status: _s(j['status']),
        openingBalance: _d(j['openingBalance']),
        salesCount: (j['salesCount'] as num?)?.toInt() ?? 0,
        salesTotal: _d(j['salesTotal']),
        returnsTotal: _d(j['returnsTotal']),
        expensesTotal: _d(j['expensesTotal']),
        customerPaymentsTotal: _d(j['customerPaymentsTotal']),
        expectedCash: _d(j['expectedCash']),
        countedCash: j['countedCash'] == null ? null : _d(j['countedCash']),
        difference: j['difference'] == null ? null : _d(j['difference']),
        differenceReason: j['differenceReason'] as String?,
        forceClosedBy: j['forceClosedBy'] as String?,
      );
}

/// وردية منسية: لسه مفتوحة بعد حد الساعات — تنبيه لصاحب المحل والمدير.
class StaleShift {
  StaleShift({
    required this.shiftId,
    required this.userId,
    required this.cashierName,
    required this.openedAt,
    required this.hoursOpen,
  });

  final String shiftId;
  final String userId;
  final String cashierName;
  final DateTime? openedAt;
  final double hoursOpen;

  factory StaleShift.fromJson(Map<String, dynamic> j) => StaleShift(
        shiftId: _s(j['shiftId']),
        userId: _s(j['userId']),
        cashierName: _s(j['cashierName']),
        openedAt: _dt(j['openedAt']),
        hoursOpen: (j['hoursOpen'] as num?)?.toDouble() ?? 0,
      );
}

/// نوع مصروف في شاشة الاختيار.
class ExpenseTypeOption {
  ExpenseTypeOption({required this.id, required this.name});

  final String id;
  final String name;

  factory ExpenseTypeOption.fromJson(Map<String, dynamic> j) => ExpenseTypeOption(
        id: _s(j['id']),
        name: _s(j['name']),
      );
}

/// مصروف اتسجل من الموبايل.
class CreatedExpense {
  CreatedExpense({
    required this.id,
    required this.expenseTypeName,
    required this.amount,
    required this.hasReceipt,
  });

  final String id;
  final String expenseTypeName;
  final double amount;
  final bool hasReceipt;

  factory CreatedExpense.fromJson(Map<String, dynamic> j) => CreatedExpense(
        id: _s(j['id']),
        expenseTypeName: _s(j['expenseTypeName']),
        amount: _d(j['amount']),
        hasReceipt: j['hasReceipt'] == true,
      );
}

/// خطة تقسيط في القايمة.
class InstallmentPlanSummary {
  InstallmentPlanSummary({
    required this.id,
    required this.invoiceNumber,
    required this.customerName,
    required this.financedAmount,
    required this.totalPaid,
    required this.paidCount,
    required this.overdueCount,
    required this.pendingCount,
    required this.isCompleted,
  });

  final String id;
  final String invoiceNumber;
  final String customerName;
  final double financedAmount;
  final double totalPaid;
  final int paidCount;
  final int overdueCount;
  final int pendingCount;
  final bool isCompleted;

  double get remaining => financedAmount - totalPaid;

  factory InstallmentPlanSummary.fromJson(Map<String, dynamic> j) => InstallmentPlanSummary(
        id: _s(j['id']),
        invoiceNumber: _s(j['invoiceNumber']),
        customerName: _s(j['customerName']),
        financedAmount: _d(j['financedAmount']),
        totalPaid: _d(j['totalPaid']),
        paidCount: (j['paidCount'] as num?)?.toInt() ?? 0,
        overdueCount: (j['overdueCount'] as num?)?.toInt() ?? 0,
        pendingCount: (j['pendingCount'] as num?)?.toInt() ?? 0,
        isCompleted: j['isCompleted'] == true,
      );
}

/// قسط واحد في الخطة.
class InstallmentRow {
  InstallmentRow({
    required this.sequence,
    required this.dueDate,
    required this.amount,
    required this.paidAmount,
    required this.isPaid,
  });

  final int sequence;
  final DateTime? dueDate;
  final double amount;
  final double paidAmount;
  final bool isPaid;

  double get remaining => amount - paidAmount;

  factory InstallmentRow.fromJson(Map<String, dynamic> j) => InstallmentRow(
        sequence: (j['sequence'] as num?)?.toInt() ?? 0,
        dueDate: _dt(j['dueDate']),
        amount: _d(j['amount']),
        paidAmount: _d(j['paidAmount']),
        isPaid: j['isPaid'] == true,
      );
}

/// خطة تقسيط بكل أقساطها.
class InstallmentPlanDetail {
  InstallmentPlanDetail({
    required this.id,
    required this.invoiceNumber,
    required this.customerName,
    required this.financedAmount,
    required this.totalPaid,
    required this.isCompleted,
    required this.installments,
  });

  final String id;
  final String invoiceNumber;
  final String customerName;
  final double financedAmount;
  final double totalPaid;
  final bool isCompleted;
  final List<InstallmentRow> installments;

  double get remaining => financedAmount - totalPaid;

  factory InstallmentPlanDetail.fromJson(Map<String, dynamic> j) => InstallmentPlanDetail(
        id: _s(j['id']),
        invoiceNumber: _s(j['invoiceNumber']),
        customerName: _s(j['customerName']),
        financedAmount: _d(j['financedAmount']),
        totalPaid: _d(j['totalPaid']),
        isCompleted: j['isCompleted'] == true,
        installments: ((j['installments'] as List?) ?? const [])
            .map((e) => InstallmentRow.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );
}

/// قسط مستحق في مدى تاريخي.
class DueInstallment {
  DueInstallment({
    required this.planId,
    required this.invoiceNumber,
    required this.customerName,
    required this.sequence,
    required this.dueDate,
    required this.remaining,
    required this.status,
  });

  final String planId;
  final String invoiceNumber;
  final String customerName;
  final int sequence;
  final DateTime? dueDate;
  final double remaining;
  final String status;

  factory DueInstallment.fromJson(Map<String, dynamic> j) => DueInstallment(
        planId: _s(j['planId']),
        invoiceNumber: _s(j['invoiceNumber']),
        customerName: _s(j['customerName']),
        sequence: (j['sequence'] as num?)?.toInt() ?? 0,
        dueDate: _dt(j['dueDate']),
        remaining: _d(j['remaining']),
        status: _s(j['status']),
      );
}

/// سطر في سجل تغييرات الأسعار.
class PriceChangeRow {
  PriceChangeRow({
    required this.oldPrice,
    required this.newPrice,
    required this.difference,
    required this.changedBy,
    required this.changedAt,
    required this.reason,
  });

  final double oldPrice;
  final double newPrice;
  final double difference;
  final String changedBy;
  final DateTime? changedAt;
  final String? reason;

  factory PriceChangeRow.fromJson(Map<String, dynamic> j) => PriceChangeRow(
        oldPrice: _d(j['oldPrice']),
        newPrice: _d(j['newPrice']),
        difference: _d(j['difference']),
        changedBy: _s(j['changedByUsername']),
        changedAt: _dt(j['changedAt']),
        reason: j['reason'] as String?,
      );
}

/// بند فاتورة قابل للرد.
class ReturnableLine {
  ReturnableLine({
    required this.salesInvoiceItemId,
    required this.itemName,
    required this.unitName,
    required this.quantity,
    required this.alreadyReturned,
    required this.returnable,
    required this.unitPrice,
  });

  final String salesInvoiceItemId;
  final String itemName;
  final String unitName;
  final double quantity;
  final double alreadyReturned;
  final double returnable;
  final double unitPrice;

  factory ReturnableLine.fromJson(Map<String, dynamic> j) => ReturnableLine(
        salesInvoiceItemId: _s(j['salesInvoiceItemId']),
        itemName: _s(j['itemName']),
        unitName: _s(j['unitName']),
        quantity: _d(j['quantity']),
        alreadyReturned: _d(j['alreadyReturned']),
        returnable: _d(j['returnable']),
        unitPrice: _d(j['unitPrice']),
      );
}

/// فاتورة جاهزة للمرتجع: بنودها وكمياتها المتاحة للرد.
class ReturnableInvoice {
  ReturnableInvoice({
    required this.id,
    required this.number,
    required this.customerName,
    required this.invoiceDate,
    required this.isOld,
    required this.items,
  });

  final String id;
  final String number;
  final String customerName;
  final DateTime? invoiceDate;

  /// فاتورة أقدم من أسبوع — المرتجع محتاج موافقة صاحب المحل.
  final bool isOld;
  final List<ReturnableLine> items;

  factory ReturnableInvoice.fromJson(Map<String, dynamic> j) => ReturnableInvoice(
        id: _s(j['id']),
        number: _s(j['number']),
        customerName: _s(j['customerName']),
        invoiceDate: _dt(j['invoiceDate']),
        isOld: j['isOld'] == true,
        items: ((j['items'] as List?) ?? const [])
            .map((e) => ReturnableLine.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );
}

/// نتيجة تسجيل المرتجع.
class CreatedReturn {
  CreatedReturn({required this.id, required this.number, required this.total});

  final String id;
  final String number;
  final double total;

  factory CreatedReturn.fromJson(Map<String, dynamic> j) => CreatedReturn(
        id: _s(j['id']),
        number: _s(j['number']),
        total: _d(j['total']),
      );
}

// ── نوع القياس في شاشة البيع (وزن / طول / عدد) ────────────────────────────
// نفس قواعد السيرفر (SaleMeasurement) عشان الشاشة والفاتورة يتفقوا:
// وزن = ٣ خانات عشرية (جرام)، طول = خانتين (سنتيمتر)، عدد = بدون كسور.

const saleMeasurementWeight = 'weight';
const saleMeasurementLength = 'length';
const saleMeasurementCount = 'count';

const _weightUnitWords = ['كجم', 'كج', 'كيلو', 'جرام', 'جم', 'kg', 'gram'];
const _lengthUnitWords = ['متر', 'سم', 'سنتيمتر', 'meter', 'cm'];

/// نوع القياس من اسم الوحدة، وعلامة الوزن على الصنف تغلب أي اسم.
String saleMeasurementKind(String? unitName, {bool isWeighed = false}) {
  if (isWeighed) return saleMeasurementWeight;
  final name = (unitName ?? '').trim().toLowerCase();
  if (name.isEmpty) return saleMeasurementCount;
  if (_weightUnitWords.any((w) => name.contains(w))) return saleMeasurementWeight;
  if (_lengthUnitWords.any((w) => name.contains(w))) return saleMeasurementLength;
  return saleMeasurementCount;
}

/// اسم الخانة اللي الكاشير بيكتب فيها: الوزن / الطول / الكمية.
String saleMeasurementLabel(String kind) => switch (kind) {
      saleMeasurementWeight => 'الوزن',
      saleMeasurementLength => 'الطول',
      _ => 'الكمية',
    };

/// عدد الخانات العشرية المسموحة للكمية.
int saleMeasurementDecimals(String kind) => switch (kind) {
      saleMeasurementWeight => 3,
      saleMeasurementLength => 2,
      _ => 0,
    };

/// تقريب الكمية لنوع القياس — نفس قاعدة السيرفر.
double roundSaleQuantity(double quantity, String kind) {
  final factor = switch (saleMeasurementDecimals(kind)) {
    3 => 1000.0,
    2 => 100.0,
    _ => 1.0,
  };
  return (quantity * factor).round() / factor;
}

/// خطوة زر +/- في السلة: نص كيلو للوزن، ووحدة كاملة غير كده.
double saleMeasurementStep(String? unitName, {bool isWeighed = false}) =>
    saleMeasurementKind(unitName, isWeighed: isWeighed) == saleMeasurementWeight ? 0.5 : 1.0;

// ── المبيعات المباشرة (شاشة صاحب المحل) ──────────────────────────────────

/// ملخص مبيعات النهاردة لحظة بلحظة + آخر الفواتير.
class LiveSales {
  LiveSales({
    required this.generatedAt,
    required this.invoiceCount,
    required this.totalSales,
    required this.cashSales,
    required this.creditSales,
    required this.returnedAmount,
    required this.averageInvoice,
    required this.recent,
  });

  final DateTime generatedAt;
  final int invoiceCount;
  final double totalSales;
  final double cashSales;
  final double creditSales;
  final double returnedAmount;
  final double averageInvoice;
  final List<LiveSaleInvoice> recent;

  factory LiveSales.fromJson(Map<String, dynamic> j) => LiveSales(
        generatedAt: DateTime.tryParse(_s(j['generatedAt']))?.toLocal() ?? DateTime.now(),
        invoiceCount: (j['invoiceCount'] as num?)?.toInt() ?? 0,
        totalSales: _d(j['totalSales']),
        cashSales: _d(j['cashSales']),
        creditSales: _d(j['creditSales']),
        returnedAmount: _d(j['returnedAmount']),
        averageInvoice: _d(j['averageInvoice']),
        recent: ((j['recent'] as List?) ?? const [])
            .map((e) => LiveSaleInvoice.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );
}

/// فاتورة في قايمة المبيعات المباشرة.
class LiveSaleInvoice {
  LiveSaleInvoice({
    required this.id,
    required this.number,
    required this.invoiceDate,
    required this.customerName,
    required this.cashierName,
    required this.warehouseName,
    required this.paymentType,
    required this.total,
    required this.returnedAmount,
  });

  final String id;
  final String number;
  final DateTime invoiceDate;
  final String? customerName;
  final String cashierName;
  final String warehouseName;
  final String paymentType;
  final double total;
  final double returnedAmount;

  bool get isCash => paymentType.toLowerCase() == 'cash';

  /// نص طريقة الدفع زي ما الكاشير بيشوفها.
  String get paymentLabel => switch (paymentType.toLowerCase()) {
        'cash' => 'كاش',
        'credit' => 'آجل',
        'installment' => 'تقسيط',
        _ => paymentType,
      };

  factory LiveSaleInvoice.fromJson(Map<String, dynamic> j) => LiveSaleInvoice(
        id: _s(j['id']),
        number: _s(j['number']),
        invoiceDate: DateTime.tryParse(_s(j['invoiceDate']))?.toLocal() ?? DateTime.now(),
        customerName: j['customerName'] == null ? null : _s(j['customerName']),
        cashierName: _s(j['cashierName']),
        warehouseName: _s(j['warehouseName']),
        paymentType: _s(j['paymentType']),
        total: _d(j['total']),
        returnedAmount: _d(j['returnedAmount']),
      );
}

// ── حركة المخزون (قراءة) ─────────────────────────────────────────────────

/// حركة المخزون: إجمالي الداخل والخارج والصافي + السطور.
class StockMovements {
  StockMovements({
    required this.inTotal,
    required this.outTotal,
    required this.netDelta,
    required this.rows,
  });

  final double inTotal;
  final double outTotal;
  final double netDelta;
  final List<StockMovementRow> rows;

  factory StockMovements.fromJson(Map<String, dynamic> j) => StockMovements(
        inTotal: _d(j['inTotal']),
        outTotal: _d(j['outTotal']),
        netDelta: _d(j['netDelta']),
        rows: ((j['rows'] as List?) ?? const [])
            .map((e) => StockMovementRow.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );
}

/// سطر حركة مخزون: صنف ومخزن ونوع الحركة والكمية.
class StockMovementRow {
  StockMovementRow({
    required this.id,
    required this.occurredAt,
    required this.itemId,
    required this.itemCode,
    required this.itemName,
    required this.warehouseName,
    required this.movementType,
    required this.typeName,
    required this.quantityDelta,
    required this.reference,
    required this.createdBy,
  });

  final String id;
  final DateTime occurredAt;
  final String itemId;
  final String itemCode;
  final String itemName;
  final String warehouseName;
  final String movementType;
  final String typeName;
  final double quantityDelta;
  final String? reference;
  final String? createdBy;

  /// دخل للمخزن ولا طلع منه.
  bool get isIn => quantityDelta > 0;

  /// اسم نوع الحركة بالعربي لو السيرفر بعته، وإلا الكود.
  String get typeLabel => typeName.isNotEmpty ? typeName : movementType;

  factory StockMovementRow.fromJson(Map<String, dynamic> j) => StockMovementRow(
        id: _s(j['id']),
        occurredAt: DateTime.tryParse(_s(j['occurredAt']))?.toLocal() ?? DateTime.now(),
        itemId: _s(j['itemId']),
        itemCode: _s(j['itemCode']),
        itemName: _s(j['itemName']),
        warehouseName: _s(j['warehouseName']),
        movementType: _s(j['movementType']),
        typeName: _s(j['typeName']),
        quantityDelta: _d(j['quantityDelta']),
        reference: j['reference'] == null ? null : _s(j['reference']),
        createdBy: j['createdBy'] == null ? null : _s(j['createdBy']),
      );
}

// ── مستند تالف ────────────────────────────────────────────────────────────

/// مستند تالف: البضاعة اللي اتلفت وسببها وقيمتها.
class DamageDocument {
  DamageDocument({
    required this.id,
    required this.number,
    required this.adjustmentDate,
    required this.warehouseName,
    required this.totalValue,
    required this.reason,
    required this.lineCount,
  });

  final String id;
  final String number;
  final DateTime adjustmentDate;
  final String warehouseName;
  final double totalValue;
  final String? reason;
  final int lineCount;

  factory DamageDocument.fromJson(Map<String, dynamic> j) => DamageDocument(
        id: _s(j['id']),
        number: _s(j['number']),
        adjustmentDate: DateTime.tryParse(_s(j['adjustmentDate']))?.toLocal() ?? DateTime.now(),
        warehouseName: _s(j['warehouseName']),
        totalValue: _d(j['totalValue']),
        reason: j['reason'] == null ? null : _s(j['reason']),
        lineCount: (j['lineCount'] as num?)?.toInt() ?? 0,
      );
}

/// بند تالف جاهز للإرسال.
class DamageLine {
  DamageLine({required this.itemId, required this.itemName, required this.quantity, this.unitCost = 0});

  final String itemId;
  final String itemName;
  final double quantity;
  final double unitCost;

  Map<String, dynamic> toJson() => {
        'itemId': itemId,
        'quantity': quantity,
        'unitCost': unitCost,
      };
}

// ── الصلاحية ──────────────────────────────────────────────────────────────

/// صنف قرب ينتهي أو انتهى: التاريخ والحالة والمتاح.
class ExpiringItem {
  ExpiringItem({
    required this.itemId,
    required this.code,
    required this.name,
    required this.productionDate,
    required this.expiryDate,
    required this.daysLeft,
    required this.status,
    required this.availableQuantity,
    required this.isActive,
  });

  final String itemId;
  final String code;
  final String name;
  final DateTime? productionDate;
  final DateTime? expiryDate;
  final int? daysLeft;

  /// expired / soon / ok / none — نفس الحالة اللي السيرفر بيحسبها.
  final String status;
  final double availableQuantity;
  final bool isActive;

  bool get isExpired => status == 'expired';

  /// نص المتبقي على الانتهاء زي ما بيتعرض في الشاشة.
  String get daysLeftLabel {
    if (expiryDate == null || daysLeft == null) return 'من غير تاريخ';
    if (daysLeft! < 0) return 'فات من ${-daysLeft!} يوم';
    if (daysLeft == 0) return 'بينتهي النهاردة';
    return 'باقي ${daysLeft!} يوم';
  }

  factory ExpiringItem.fromJson(Map<String, dynamic> j) => ExpiringItem(
        itemId: _s(j['itemId']),
        code: _s(j['code']),
        name: _s(j['name']),
        productionDate: DateTime.tryParse(_s(j['productionDate'])),
        expiryDate: DateTime.tryParse(_s(j['expiryDate'])),
        daysLeft: (j['daysLeft'] as num?)?.toInt(),
        status: _s(j['status']),
        availableQuantity: _d(j['availableQuantity']),
        isActive: j['isActive'] != false,
      );
}

// ── تحويلات المخزون: الاستلام ─────────────────────────────────────────────

/// تحويل مخزون جاهز للاستلام.
class StockTransferSummary {
  StockTransferSummary({
    required this.id,
    required this.number,
    required this.transferDate,
    required this.fromWarehouseName,
    required this.toWarehouseName,
    required this.status,
    required this.statusName,
    required this.notes,
    required this.lines,
  });

  final String id;
  final String number;
  final DateTime transferDate;
  final String fromWarehouseName;
  final String toWarehouseName;
  final String status;
  final String statusName;
  final String? notes;
  final List<StockTransferLineRow> lines;

  bool get isSent => status.toLowerCase() == 'sent';
  bool get isReceived => status.toLowerCase() == 'received';

  /// المتبقي الكلي على التحويل — صفر معناه اتاستلم كله.
  double get remainingTotal =>
      lines.fold(0, (sum, line) => sum + line.remainingQuantity);

  factory StockTransferSummary.fromJson(Map<String, dynamic> j) => StockTransferSummary(
        id: _s(j['id']),
        number: _s(j['number']),
        transferDate: DateTime.tryParse(_s(j['transferDate']))?.toLocal() ?? DateTime.now(),
        fromWarehouseName: _s(j['fromWarehouseName']),
        toWarehouseName: _s(j['toWarehouseName']),
        status: _s(j['status']),
        statusName: _s(j['statusName']),
        notes: j['notes'] == null ? null : _s(j['notes']),
        lines: ((j['lines'] as List?) ?? const [])
            .map((e) => StockTransferLineRow.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );
}

/// بند في التحويل: المرسل والمستلم والمتبقي.
class StockTransferLineRow {
  StockTransferLineRow({
    required this.lineId,
    required this.itemId,
    required this.itemName,
    required this.quantity,
    required this.receivedQuantity,
    required this.remainingQuantity,
  });

  final String lineId;
  final String itemId;
  final String itemName;
  final double quantity;
  final double receivedQuantity;
  final double remainingQuantity;

  bool get isDone => remainingQuantity <= 0;

  factory StockTransferLineRow.fromJson(Map<String, dynamic> j) => StockTransferLineRow(
        lineId: _s(j['lineId']),
        itemId: _s(j['itemId']),
        itemName: _s(j['itemName']),
        quantity: _d(j['quantity']),
        receivedQuantity: _d(j['receivedQuantity']),
        remainingQuantity: _d(j['remainingQuantity']),
      );
}

// ── الجرد الأعمى ──────────────────────────────────────────────────────────

/// جلسة جرد: الحالة والبنود. رصيد النظام والفرق بيوصلوا فاضيين طول ما العد شغال.
class StocktakeSummary {
  StocktakeSummary({
    required this.id,
    required this.number,
    required this.warehouseId,
    required this.warehouseName,
    required this.status,
    required this.statusName,
    required this.startedAt,
    required this.submittedAt,
    required this.approvedAt,
    required this.approvalReason,
    required this.hasVariance,
    required this.lines,
  });

  final String id;
  final String number;
  final String warehouseId;
  final String warehouseName;
  final String status;
  final String statusName;
  final DateTime startedAt;
  final DateTime? submittedAt;
  final DateTime? approvedAt;
  final String? approvalReason;
  final bool hasVariance;
  final List<StocktakeCountLine> lines;

  bool get isCounting => status.toLowerCase() == 'counting';
  bool get isPendingApproval => status.toLowerCase() == 'pendingapproval';
  bool get isApproved => status.toLowerCase() == 'approved';

  factory StocktakeSummary.fromJson(Map<String, dynamic> j) => StocktakeSummary(
        id: _s(j['id']),
        number: _s(j['number']),
        warehouseId: _s(j['warehouseId']),
        warehouseName: _s(j['warehouseName']),
        status: _s(j['status']),
        statusName: _s(j['statusName']),
        startedAt: DateTime.tryParse(_s(j['startedAt']))?.toLocal() ?? DateTime.now(),
        submittedAt: j['submittedAt'] == null ? null : DateTime.tryParse(_s(j['submittedAt']))?.toLocal(),
        approvedAt: j['approvedAt'] == null ? null : DateTime.tryParse(_s(j['approvedAt']))?.toLocal(),
        approvalReason: j['approvalReason'] == null ? null : _s(j['approvalReason']),
        hasVariance: j['hasVariance'] == true,
        lines: ((j['lines'] as List?) ?? const [])
            .map((e) => StocktakeCountLine.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );
}

/// بند جرد: الكمية المعدودة، ورصيد النظام/الفرق للمالك بعد التسليم بس.
class StocktakeCountLine {
  StocktakeCountLine({
    required this.id,
    required this.itemId,
    required this.itemCode,
    required this.itemName,
    required this.countedQuantity,
    required this.systemQuantity,
    required this.variance,
  });

  final String id;
  final String itemId;
  final String itemCode;
  final String itemName;
  final double countedQuantity;
  final double? systemQuantity;
  final double? variance;

  bool get hasVariance => variance != null && variance != 0;

  factory StocktakeCountLine.fromJson(Map<String, dynamic> j) => StocktakeCountLine(
        id: _s(j['id']),
        itemId: _s(j['itemId']),
        itemCode: _s(j['itemCode']),
        itemName: _s(j['itemName']),
        countedQuantity: _d(j['countedQuantity']),
        systemQuantity: j['systemQuantity'] == null ? null : _d(j['systemQuantity']),
        variance: j['variance'] == null ? null : _d(j['variance']),
      );
}

// ── استلام مشتريات ───────────────────────────────────────────────────────

/// فاتورة شراء في القايمة: المورد والمخزن والإجمالي والمدفوع.
class PurchaseInvoiceRow {
  PurchaseInvoiceRow({
    required this.id,
    required this.number,
    required this.invoiceDate,
    required this.supplierName,
    required this.warehouseName,
    required this.paymentType,
    required this.total,
    required this.paidAmount,
    required this.remainingAmount,
  });

  final String id;
  final String number;
  final DateTime invoiceDate;
  final String supplierName;
  final String warehouseName;
  final String paymentType;
  final double total;
  final double paidAmount;
  final double remainingAmount;

  bool get isPaid => remainingAmount <= 0;

  String get paymentLabel => switch (paymentType.toLowerCase()) {
        'cash' => 'كاش',
        'credit' => 'آجل',
        'installment' => 'تقسيط',
        _ => paymentType,
      };

  factory PurchaseInvoiceRow.fromJson(Map<String, dynamic> j) => PurchaseInvoiceRow(
        id: _s(j['id']),
        number: _s(j['number']),
        invoiceDate: DateTime.tryParse(_s(j['invoiceDate']))?.toLocal() ?? DateTime.now(),
        supplierName: _s(j['supplierName']),
        warehouseName: _s(j['warehouseName']),
        paymentType: _s(j['paymentType']),
        total: _d(j['total']),
        paidAmount: _d(j['paidAmount']),
        remainingAmount: _d(j['remainingAmount']),
      );
}

/// بند استلام مشتريات: الصنف والوحدة والكمية والسعر اللي وصلوا فعلاً.
class PurchaseReceiveLine {
  PurchaseReceiveLine({
    required this.itemId,
    required this.itemName,
    required this.itemUnitId,
    required this.unitName,
    required this.quantity,
    required this.unitCost,
  });

  final String itemId;
  final String itemName;
  final String itemUnitId;
  final String unitName;
  final double quantity;
  final double unitCost;

  double get lineTotal => quantity * unitCost;

  PurchaseReceiveLine copyWith({double? quantity, double? unitCost}) => PurchaseReceiveLine(
        itemId: itemId,
        itemName: itemName,
        itemUnitId: itemUnitId,
        unitName: unitName,
        quantity: quantity ?? this.quantity,
        unitCost: unitCost ?? this.unitCost,
      );

  Map<String, dynamic> toJson() => {
        'itemId': itemId,
        'itemUnitId': itemUnitId,
        'quantity': quantity,
        'unitCost': unitCost,
      };
}

// ── إشعارات التطبيق ───────────────────────────────────────────────────────

/// إشعار جوه التطبيق: نوعه ونصه ومقروء ولا لأ.
class AppNotification {
  AppNotification({
    required this.id,
    required this.kind,
    required this.message,
    required this.dueDate,
    required this.isRead,
    required this.createdAt,
    required this.customerName,
    required this.invoiceNumber,
  });

  final String id;

  /// InstallmentDue / VoucherOverReference — نوع الإشعار زي ما السيرفر بيرجّعه.
  final String kind;
  final String message;
  final DateTime dueDate;
  final bool isRead;
  final DateTime createdAt;
  final String? customerName;
  final String? invoiceNumber;

  /// اسم النوع بالعربي زي ما المالك بيشوفه في الإعدادات.
  String get kindLabel => switch (kind) {
        'InstallmentDue' => 'قسط مستحق',
        'VoucherOverReference' => 'سند تعدّى الحد',
        _ => kind,
      };

  factory AppNotification.fromJson(Map<String, dynamic> j) => AppNotification(
        id: _s(j['id']),
        kind: _s(j['kind']),
        message: _s(j['message']),
        dueDate: DateTime.tryParse(_s(j['dueDate']))?.toLocal() ?? DateTime.now(),
        isRead: j['isRead'] == true,
        createdAt: DateTime.tryParse(_s(j['createdAt']))?.toLocal() ?? DateTime.now(),
        customerName: j['customerName'] == null ? null : _s(j['customerName']),
        invoiceNumber: j['invoiceNumber'] == null ? null : _s(j['invoiceNumber']),
      );
}

/// نتيجة قايمة الإشعارات: العناصر وعدد غير المقروء.
class NotificationsFeed {
  NotificationsFeed({required this.items, required this.unreadCount});

  final List<AppNotification> items;
  final int unreadCount;

  factory NotificationsFeed.fromJson(Map<String, dynamic> j) => NotificationsFeed(
        items: ((j['items'] as List?) ?? const [])
            .map((e) => AppNotification.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
        unreadCount: (j['unreadCount'] as num?)?.toInt() ?? 0,
      );
}

/// إعدادات الإشعارات: الأيام قبل الاستحقاق وتفعيل كل نوع على حدة.
class NotificationSettingsView {
  NotificationSettingsView({
    required this.installmentLeadDays,
    required this.installmentDueEnabled,
    required this.voucherOverReferenceEnabled,
  });

  final int installmentLeadDays;
  final bool installmentDueEnabled;
  final bool voucherOverReferenceEnabled;

  factory NotificationSettingsView.fromJson(Map<String, dynamic> j) => NotificationSettingsView(
        installmentLeadDays: (j['installmentLeadDays'] as num?)?.toInt() ?? 1,
        installmentDueEnabled: j['installmentDueEnabled'] != false,
        voucherOverReferenceEnabled: j['voucherOverReferenceEnabled'] != false,
      );
}
