import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api/api_client.dart';
import 'data/app_state.dart';
import 'data/device_info.dart';
import 'data/local_store.dart';
import 'data/repository.dart';
import 'data/models.dart';
import 'screens/home_screen.dart';
import 'screens/shift_screen.dart';
import 'screens/login_screen.dart';
import 'theme/clever_theme.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  final prefs = await SharedPreferences.getInstance();
  final store = await LocalStore.open();
  final savedBaseUrl = prefs.getString('baseUrl') ?? '';
  final savedToken = prefs.getString('token');

  final api = ApiClient(baseUrl: savedBaseUrl, token: savedToken);

  late final AppState state;
  final repository = Repository(
    api: api,
    store: store,
    onUnauthorized: () {
      // التوكن انتهى — نرجّعه لشاشة الدخول
      state.logout();
    },
  );

  final device = await resolveDeviceIdentity();

  state = AppState(
    api: api,
    store: store,
    prefs: prefs,
    repository: repository,
    device: device,
  );

  runApp(CleverApp(state: state));
}

class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  static AppState of(BuildContext context) {
    final scope = context.dependOnInheritedWidgetOfExactType<AppScope>();
    assert(scope != null, 'AppScope مش موجود في الشجرة');
    return scope!.notifier!;
  }
}

class CleverApp extends StatelessWidget {
  const CleverApp({super.key, required this.state});

  final AppState state;

  @override
  Widget build(BuildContext context) {
    return AppScope(
      state: state,
      child: MaterialApp(
        title: 'كليفر',
        debugShowCheckedModeBanner: false,
        theme: cleverTheme(),
        locale: const Locale('ar'),
        supportedLocales: const [Locale('ar')],
        localizationsDelegates: const [
          GlobalMaterialLocalizations.delegate,
          GlobalWidgetsLocalizations.delegate,
          GlobalCupertinoLocalizations.delegate,
        ],
        builder: (context, child) => Directionality(
          textDirection: TextDirection.rtl,
          child: child ?? const SizedBox.shrink(),
        ),
        home: const RootGate(),
      ),
    );
  }
}

class RootGate extends StatelessWidget {
  const RootGate({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return state.isLoggedIn ? ShiftGate(state: state) : LoginScreen(state: state);
  }
}

/// بوابة الوردية: التطبيق ما بيفتحش لغير صاحب المحل والمدير غير لما تكون الوردية
/// المفتوحة فعلاً ورديته هو. الفحص بيحصل عند فتح التطبيق وبعد كل دخول — مش جوه
/// الشاشات بس. ولو الوردية المفتوحة على اسم حد تاني، التطبيق بيقفل تمامًا.
class ShiftGate extends StatefulWidget {
  const ShiftGate({super.key, required this.state});

  final AppState state;

  @override
  State<ShiftGate> createState() => _ShiftGateState();
}

class _ShiftGateState extends State<ShiftGate> {
  bool _checking = true;
  String? _error;
  ShiftInfo? _shift;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _check());
  }

  Future<void> _check() async {
    if (!mounted) return;
    final state = widget.state;
    if (!state.isLoggedIn) return;

    // صاحب المحل والمدير مالهمش قيد وردية.
    if (state.isManagerOrAdmin) {
      setState(() {
        _checking = false;
        _error = null;
      });
      return;
    }

    setState(() {
      _checking = true;
      _error = null;
    });

    try {
      final shift = await state.repository.currentShiftSafe();
      if (!mounted) return;
      setState(() {
        _shift = shift;
        _checking = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e is ApiException ? e.message : '$e';
        _checking = false;
      });
    }
  }

  Future<void> _logout() async {
    await widget.state.logout();
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;
    if (state.isManagerOrAdmin) {
      return HomeScreen(state: state);
    }

    if (_checking) {
      return const Scaffold(
        body: Center(child: CircularProgressIndicator(color: CleverColors.brandGreen)),
      );
    }

    if (_error != null) {
      return _blocked(
        icon: Icons.cloud_off,
        title: 'مش قادر أتأكد من الوردية',
        message: 'الخدمة على الكمبيوتر مش بترد.\n$_error',
        onRetry: _check,
      );
    }

    final shift = _shift;
    final openShift = shift != null && shift.isOpen ? shift : null;

    if (openShift != null && !state.ownsShift(openShift)) {
      return _blocked(
        icon: Icons.lock_outline,
        title: 'الوردية مفتوحة على اسم ${openShift.cashierName}',
        message: 'التطبيق مش هيفتح لحد ما الوردية دي تتقفل.\n'
            'لو الوردية بتاعتك، اقفلها من الجهاز اللي فتحتها عليه وافتح وردية جديدة من هنا.',
        onRetry: _check,
      );
    }

    if (openShift == null) {
      // مفيش وردية مفتوحة: الموظف يفتح ورديته الأول — وبعد ما يفتحها البوابة بتعيد الفحص.
      return Scaffold(
        appBar: AppBar(title: const Text('الوردية')),
        body: ShiftScreen(state: state, onChanged: _check),
      );
    }

    return HomeScreen(state: state);
  }

  Widget _blocked({
    required IconData icon,
    required String title,
    required String message,
    required Future<void> Function() onRetry,
  }) {
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(icon, size: 48, color: CleverColors.textMuted),
                const SizedBox(height: 16),
                Text(
                  title,
                  textAlign: TextAlign.center,
                  style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 10),
                Text(
                  message,
                  textAlign: TextAlign.center,
                  style: const TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.8),
                ),
                const SizedBox(height: 20),
                FilledButton.icon(
                  onPressed: () => onRetry(),
                  icon: const Icon(Icons.refresh),
                  label: const Text('جرّب تاني'),
                ),
                const SizedBox(height: 8),
                OutlinedButton(
                  onPressed: _logout,
                  child: const Text('تسجيل الخروج'),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
