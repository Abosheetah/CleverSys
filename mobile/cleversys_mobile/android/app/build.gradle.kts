plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
    // إعدادات Firebase (google-services.json) — قراءة المشروع تلقائيًا للـPush
    id("com.google.gms.google-services")
}

android {
    namespace = "com.cleversys.cleversys_mobile"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // TODO: Specify your own unique Application ID (https://developer.android.com/studio/build/application-id.html).
        applicationId = "com.cleversys.cleversys_mobile"
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = 24
        targetSdk = flutter.targetSdkVersion
        // Uses the version code from pubspec.yaml. When using split APKs, 1000 * ABI_VERSION
        // is added automatically by Flutter. (https://developer.android.com/studio/build/configure-apk-splits#configure-APK-versions)
        // You can force using the value of versionCode by specifying the `-P force-version-code-ignoring-abi=true`
        // flag during build.
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    signingConfigs {
        // مفتاح تثبيت ثابت لتطبيق الموبايل (مش مفتاح نشر على Google Play).
        // الهدف إن كل نسخة تتوقّع بنفس المفتاح، فالتحديث يتركب فوق القديم من غير حذف.
        create("cleversysTest") {
            storeFile = file("cleversys-test-release.jks")
            storePassword = "cleversys"
            keyAlias = "cleversys"
            keyPassword = "cleversys"
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.getByName("cleversysTest")
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}
