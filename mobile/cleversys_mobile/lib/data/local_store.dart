import 'dart:convert';

import 'package:path/path.dart' as p;
import 'package:sqflite/sqflite.dart';

import 'models.dart';

/// تخزين أوفلاين: كاش لكل شاشة (JSON + وقت آخر تحديث) + جداول أصناف وعملاء للمزامنة.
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
        await db.execute(_pendingSalesTable);
      },
      onUpgrade: (db, oldVersion, newVersion) async {
        // الإصدار 2: طابور تذاكر البيع اللي اتحفظت على الموبايل وقت انقطاع الشبكة.
        if (oldVersion < 2) {
          await db.execute(_pendingSalesTable);
        }
      },
    );

    return LocalStore._(db);
  }

  /// تذاكر البيع المستنية المزامنة — كل تذكرة بمعرّف من الموبايل
  /// (clientRequestId) عشان إعادة الإرسال ما تعملش فاتورة مكررة.
  static const _pendingSalesTable = '''
    CREATE TABLE IF NOT EXISTS pending_sales (
      client_request_id TEXT PRIMARY KEY,
      payload TEXT NOT NULL,
      created_at TEXT NOT NULL,
      attempts INTEGER NOT NULL DEFAULT 0,
      last_error TEXT,
      receipt TEXT
    )
  ''';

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

  Future<void> upsertItems(List<Map<String, Object?>> rows) async {
    final batch = _db.batch();
    for (final row in rows) {
      batch.insert('items', row, conflictAlgorithm: ConflictAlgorithm.replace);
    }
    await batch.commit(noResult: true);
  }

  Future<void> upsertCustomers(List<Map<String, Object?>> rows) async {
    final batch = _db.batch();
    for (final row in rows) {
      batch.insert('customers', row, conflictAlgorithm: ConflictAlgorithm.replace);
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

  // ── طابور تذاكر البيع (أوفلاين) ─────────────────────────────────────────

  /// حفظ تذكرة في الطابور. نفس المعرّف لو اتخزن تاني بيستبدل القديمة.
  Future<void> enqueueSale(String clientRequestId, String payloadJson) async {
    await _db.insert(
      'pending_sales',
      {
        'client_request_id': clientRequestId,
        'payload': payloadJson,
        'created_at': DateTime.now().toUtc().toIso8601String(),
        'attempts': 0,
        'last_error': null,
        'receipt': null,
      },
      conflictAlgorithm: ConflictAlgorithm.replace,
    );
  }

  Future<List<PendingSale>> pendingSales() async {
    final rows = await _db.query('pending_sales', orderBy: 'created_at ASC');
    return rows.map(PendingSale.fromRow).toList();
  }

  Future<int> pendingSaleCount() async {
    final rows = await _db.rawQuery('SELECT COUNT(*) AS c FROM pending_sales');
    return (rows.first['c'] as num?)?.toInt() ?? 0;
  }

  /// التذكرة اترحلت: بنشيلها من الطابور.
  Future<void> completePendingSale(String clientRequestId) async {
    await _db.delete('pending_sales',
        where: 'client_request_id = ?', whereArgs: [clientRequestId]);
  }

  /// محاولة فاشلة (شبكة أو رفض من السيرفر): بنسجل الخطأ ونزوّد العدّاد.
  Future<void> failPendingSale(String clientRequestId, String error) async {
    await _db.rawUpdate(
      'UPDATE pending_sales SET attempts = attempts + 1, last_error = ? WHERE client_request_id = ?',
      [error, clientRequestId],
    );
  }
}
