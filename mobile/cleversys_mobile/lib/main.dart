import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api/api_client.dart';
import 'data/app_state.dart';
import 'data/device_info.dart';
import 'data/local_store.dart';
import 'data/repository.dart';
import 'screens/home_screen.dart';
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
    return state.isLoggedIn ? HomeScreen(state: state) : LoginScreen(state: state);
  }
}

