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
import 'screens/login_screen.dart';
import 'theme/clever_theme.dart';
import 'widgets/shift_notice.dart';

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

  // الجهاز بيتعرّف على نفسه للسيرفر وقت الدخول: معرّف ثابت + وصف مقروء.
  api.deviceId = prefs.getString('deviceTag') ?? '';
  api.deviceName = device.label;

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
/// فتح الوردية وقفلها من البرنامج على الكمبيوتر بس — مفيش أي إجراء من التطبيق.
class ShiftGate extends StatefulWidget {
  const ShiftGate({super.key, required this.state});

  final AppState state;

  @override
  State<ShiftGate> createState() => _ShiftGateState();
}

class _ShiftGateState extends State<ShiftGate> with WidgetsBindingObserver {
  bool _checking = true;
  String? _error;
  ShiftInfo? _shift;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    WidgetsBinding.instance.addPostFrameCallback((_) => _check());
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  /// رجوع التطبيق من الخلفية = فحص جديد — الوردية ممكن تكون اتقفلت أو اتفتحت
  /// على اسم حد تاني في البرنامج على الكمبيوتر.
  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      _check();
    }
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
      final shift = await state.repository.activeShiftSafe();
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
      return ShiftNotice(
        icon: Icons.cloud_off,
        title: 'مش قادر أتأكد من الوردية',
        message: 'الخدمة على الكمبيوتر مش بترد.\n$_error',
        onRefresh: _check,
        onLogout: _logout,
      );
    }

    final shift = _shift;
    final openShift = shift != null && shift.isOpen ? shift : null;

    if (openShift != null && !state.ownsShift(openShift)) {
      return ShiftNotice(
        title: 'الوردية المفتوحة على اسم ${openShift.cashierName}',
        message: 'مش من حقك تدخل: الوردية المفتوحة على النظام مش بتاعتك.\n'
            'لازم تسجّل الدخول من حساب صاحب الوردية، أو تتقفل الوردية دي من '
            'برنامج كليفر على الكمبيوتر.',
        onRefresh: _check,
        onLogout: _logout,
      );
    }

    if (openShift == null) {
      // فتح الوردية وقفلها من البرنامج على الكمبيوتر بس — مفيش أي إجراء من الموبايل.
      return ShiftNotice(
        icon: Icons.point_of_sale_outlined,
        title: 'مفيش وردية مفتوحة باسمك',
        message: 'فتح الوردية وقفلها بيحصل من برنامج كليفر على الكمبيوتر بس.\n'
            'اطلب من صاحب المحل يفتح ورديتك من هناك، وبعدها اضغط «تحديث».',
        onRefresh: _check,
        onLogout: _logout,
      );
    }

    return HomeScreen(state: state);
  }
}
