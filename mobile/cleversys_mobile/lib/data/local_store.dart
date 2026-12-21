import 'dart:convert';

import 'package:path/path.dart' as p;
import 'package:sqflite/sqflite.dart';

/// تخزين أوفلاين: كاش لكل شاشة (JSON + وقت آخر تحديث) + جداول أصناف وعملاء وموردين
/// للمزامنة + طابور السندات اللي مستنية الترحيل.
class LocalStore {
  LocalStore._(this._db);

  final Database _db;

  static Future<LocalStore> open() async {
    final dir = await getDatabasesPath();
    final db = await openDatabase(
      p.join(dir, 'cleversys_mobile.db'),
      version: 2,
      onCreate: (db, version) async {
        await db.execute('''
          CREATE TABLE cache (
            key TEXT PRIMARY KEY,
            value TEXT NOT NULL,
            updated_at TEXT NOT NULL
          )
        ''');
        await db.execute('''
          CREATE TABLE items (
            id TEXT PRIMARY KEY,
            code TEXT,
            name TEXT,
            unit_name TEXT,
            selling_price REAL,
            quantity REAL,
            danger_quantity REAL,
            is_active INTEGER,
            is_deleted INTEGER,
            updated_at TEXT
          )
        ''');
        await db.execute('''
          CREATE TABLE customers (
            id TEXT PRIMARY KEY,
            code TEXT,
            name TEXT,
            mobile TEXT,
            credit_limit REAL,
            is_active INTEGER,
            is_deleted INTEGER,
            updated_at TEXT
          )
        ''');
        await _createSuppliers(db);
        await _createVouchers(db);
      },
      onUpgrade: (db, oldVersion, newVersion) async {
        // الترقية من نسخة 1 (قبل السندات): بنضيف الجدولين بس، والبيانات القديمة زي ما هي.
        if (oldVersion < 2) {
          await _createSuppliers(db);
          await _createVouchers(db);
        }
      },
    );

    return LocalStore._(db);
  }

  static Future<void> _createSuppliers(Database db) => db.execute('''
        CREATE TABLE IF NOT EXISTS suppliers (
          id TEXT PRIMARY KEY,
          code TEXT,
          name TEXT,
          mobile TEXT,
          credit_limit REAL,
          is_active INTEGER,
          is_deleted INTEGER,
          updated_at TEXT
        )
      ''');

  static Future<void> _createVouchers(Database db) => db.execute('''
        CREATE TABLE IF NOT EXISTS vouchers (
          client_request_id TEXT PRIMARY KEY,
          kind TEXT NOT NULL,
          party_id TEXT NOT NULL,
          party_name TEXT NOT NULL,
          amount REAL NOT NULL,
          method TEXT NOT NULL,
          notes TEXT,
          created_at TEXT NOT NULL,
          status TEXT NOT NULL,
          server_number TEXT,
          error TEXT,
          posted_at_utc TEXT,
          created_by TEXT
        )
      ''');

  Future<void> putCache(String key, Object jsonValue) async {
    await _db.insert(
      'cache',
      {
        'key': key,
        'value': jsonEncode(jsonValue),
        'updated_at': DateTime.now().toUtc().toIso8601String(),
      },
      conflictAlgorithm: ConflictAlgorithm.replace,
    );
  }

  Future<String?> getCache(String key) async {
    final rows = await _db.query('cache', where: 'key = ?', whereArgs: [key], limit: 1);
    if (rows.isEmpty) return null;
    return rows.first['value'] as String?;
  }

  Future<DateTime?> getCacheTime(String key) async {
    final rows = await _db.query('cache', where: 'key = ?', whereArgs: [key], limit: 1);
    if (rows.isEmpty) return null;
    return DateTime.tryParse('${rows.first['updated_at']}')?.toLocal();
  }

  Future<void> upsertItems(List<Map<String, Object?>> rows) => _upsert('items', rows);

  Future<void> upsertCustomers(List<Map<String, Object?>> rows) => _upsert('customers', rows);

  Future<void> upsertSuppliers(List<Map<String, Object?>> rows) => _upsert('suppliers', rows);

  Future<void> _upsert(String table, List<Map<String, Object?>> rows) async {
    if (rows.isEmpty) return;

    final batch = _db.batch();
    for (final row in rows) {
      batch.insert(table, row, conflictAlgorithm: ConflictAlgorithm.replace);
    }
    await batch.commit(noResult: true);
  }

  Future<int> countItems() async {
    final rows = await _db.rawQuery('SELECT COUNT(*) AS c FROM items WHERE is_deleted = 0');
    return (rows.first['c'] as num?)?.toInt() ?? 0;
  }

  Future<int> countCustomers() async {
    final rows = await _db.rawQuery('SELECT COUNT(*) AS c FROM customers WHERE is_deleted = 0');
    return (rows.first['c'] as num?)?.toInt() ?? 0;
  }

  /// بحث محلي في العملاء (kind = customer) أو الموردين (kind = supplier) — شغال أوفلاين.
  Future<List<Map<String, Object?>>> searchParties(String kind, String term, {int limit = 50}) async {
    final table = kind == 'supplier' ? 'suppliers' : 'customers';
    final value = term.trim();

    if (value.isEmpty) {
      return _db.query(
        table,
        where: 'is_deleted = 0',
        orderBy: 'name COLLATE NOCASE',
        limit: limit,
      );
    }

    final like = '%$value%';
    return _db.query(
      table,
      where: 'is_deleted = 0 AND (name LIKE ? OR code LIKE ? OR mobile LIKE ?)',
      whereArgs: [like, like, like],
      orderBy: 'name COLLATE NOCASE',
      limit: limit,
    );
  }

  Future<void> saveVoucher(Map<String, Object?> row) async {
    await _db.insert('vouchers', row, conflictAlgorithm: ConflictAlgorithm.replace);
  }

  Future<void> updateVoucher(
    String clientRequestId, {
    required String status,
    String? number,
    String? error,
    String? postedAtUtc,
    String? createdBy,
  }) async {
    final values = <String, Object?>{
      'status': status,
      if (number != null) 'server_number': number,
      if (error != null) 'error': error,
      if (postedAtUtc != null) 'posted_at_utc': postedAtUtc,
      if (createdBy != null) 'created_by': createdBy,
    };

    await _db.update(
      'vouchers',
      values,
      where: 'client_request_id = ?',
      whereArgs: [clientRequestId],
    );
  }

  Future<List<Map<String, Object?>>> vouchers({int limit = 200}) =>
      _db.query('vouchers', orderBy: 'created_at DESC', limit: limit);

  Future<List<Map<String, Object?>>> pendingVouchers() => _db.query(
        'vouchers',
        where: 'status = ?',
        whereArgs: ['pending'],
        orderBy: 'created_at ASC',
      );
}
