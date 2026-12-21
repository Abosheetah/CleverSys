import 'dart:convert';

import 'package:path/path.dart' as p;
import 'package:sqflite/sqflite.dart';

/// تخزين أوفلاين: كاش لكل شاشة (JSON + وقت آخر تحديث) + جداول أصناف وعملاء للمزامنة.
class LocalStore {
  LocalStore._(this._db);

  final Database _db;

  static Future<LocalStore> open() async {
    final dir = await getDatabasesPath();
    final db = await openDatabase(
      p.join(dir, 'cleversys_mobile.db'),
      version: 1,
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
      },
    );

    return LocalStore._(db);
  }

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
}
