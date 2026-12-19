plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "com.bdfr.zurvan"
    compileSdk = 35

    // Share zodiac vector catalog with the desktop build without duplicating assets.
    sourceSets.getByName("main").assets.srcDir("../../../picture/zodiac")
    // Bundle the exact same original clock PNGs used by Windows.
    sourceSets.getByName("main").assets.srcDir("../../../picture/clock")
    sourceSets.getByName("main").assets.srcDir("../../../data/occasions")

    buildFeatures {
        compose = true
        buildConfig = true
    }

    val deskApiBaseUrl = providers.gradleProperty("ZURVAN_DESK_API_BASE_URL")
        .orElse("https://yztithydgdvydaktuxlw.supabase.co/functions/v1/zurvan-desk-api")
        .get()
    val deskPublishableKey = providers.gradleProperty("ZURVAN_DESK_SUPABASE_PUBLISHABLE_KEY")
        .orElse("sb_publishable_UAKFYbxgWOCVRDDdv_0JLg_oIIiubmT")
        .get()
    val collaborationApiBaseUrl = providers.gradleProperty("ZURVAN_COLLAB_API_BASE_URL")
        .orElse("https://yztithydgdvydaktuxlw.supabase.co/functions/v1/zurvan-collaboration")
        .get()

    defaultConfig {
        applicationId = "com.bdfr.zurvan"
        val issuerPublicKey = providers.gradleProperty("ZURVAN_LICENSE_PUBLIC_KEY_B64")
            .orElse("").get()
        buildConfigField("String", "LICENSE_PUBLIC_KEY_B64", "\"" + issuerPublicKey + "\"")
        minSdk = 26
        targetSdk = 35
        // Override on CI for monotonically increasing installable release builds.
        versionCode = providers.gradleProperty("ZURVAN_VERSION_CODE").orElse("68").get().toInt()
        versionName = providers.gradleProperty("ZURVAN_VERSION_NAME").orElse("0.6.0-beta.9").get()
        buildConfigField(
            "String",
            "DESK_API_BASE_URL",
            "\"$deskApiBaseUrl\""
        )
        buildConfigField(
            "String",
            "DESK_SUPABASE_PUBLISHABLE_KEY",
            "\"$deskPublishableKey\""
        )
        buildConfigField(
            "String",
            "COLLAB_API_BASE_URL",
            "\"$collaborationApiBaseUrl\""
        )
    }

    // These environment variables are supplied by GitHub Actions secrets only.
    // Never put a release keystore or its password in source control.
    val releaseKeystorePath = providers.environmentVariable("ZURVAN_ANDROID_KEYSTORE_PATH").orNull
    val releaseStorePassword = providers.environmentVariable("ZURVAN_ANDROID_STORE_PASSWORD").orNull
    val releaseKeyAlias = providers.environmentVariable("ZURVAN_ANDROID_KEY_ALIAS").orNull
    val releaseKeyPassword = providers.environmentVariable("ZURVAN_ANDROID_KEY_PASSWORD").orNull
    val hasReleaseSigning = listOf(
        releaseKeystorePath, releaseStorePassword, releaseKeyAlias, releaseKeyPassword
    ).all { !it.isNullOrBlank() }

    if (hasReleaseSigning) {
        signingConfigs {
            create("kaliiaRelease") {
                storeFile = file(releaseKeystorePath!!)
                storeType = "PKCS12"
                storePassword = releaseStorePassword
                keyAlias = releaseKeyAlias
                keyPassword = releaseKeyPassword
            }
        }
    }
    buildTypes {
        getByName("debug") {
            // Use the same persistent signing identity as Release so every CI
            // debug build can update the installed app without signature mismatch.
            if (hasReleaseSigning) {
                signingConfig = signingConfigs.getByName("kaliiaRelease")
            }
        }
        getByName("release") {
            if (hasReleaseSigning) {
                signingConfig = signingConfigs.getByName("kaliiaRelease")
            }
        }
    }

    val releaseKeystore = providers.environmentVariable("ZURVAN_ANDROID_KEYSTORE_PATH").orNull
    val releaseStorePassword = providers.environmentVariable("ZURVAN_ANDROID_STORE_PASSWORD").orNull
    val releaseKeyAlias = providers.environmentVariable("ZURVAN_ANDROID_KEY_ALIAS").orNull
    val releaseKeyPassword = providers.environmentVariable("ZURVAN_ANDROID_KEY_PASSWORD").orNull

    if (!releaseKeystore.isNullOrBlank() &&
        !releaseStorePassword.isNullOrBlank() &&
        !releaseKeyAlias.isNullOrBlank() &&
        !releaseKeyPassword.isNullOrBlank()
    ) {
        signingConfigs {
            create("production") {
                storeFile = file(releaseKeystore)
                storePassword = releaseStorePassword
                keyAlias = releaseKeyAlias
                keyPassword = releaseKeyPassword
            }
        }
        buildTypes.getByName("release").signingConfig = signingConfigs.getByName("production")
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    kotlinOptions {
        jvmTarget = "17"
    }
}

dependencies {
    val composeBom = platform("androidx.compose:compose-bom:2025.01.01")
    implementation(composeBom)
    androidTestImplementation(composeBom)

    implementation("androidx.core:core-ktx:1.15.0")
    implementation("androidx.work:work-runtime-ktx:2.10.0")
    implementation("androidx.activity:activity-compose:1.10.0")
    // Keep Fragment newer than 1.3.0 for Activity Result permission handling and release lint.
    implementation("androidx.fragment:fragment-ktx:1.8.5")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.material:material-icons-extended")
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.ui:ui-tooling-preview")
    implementation("androidx.lifecycle:lifecycle-runtime-compose:2.8.7")
    implementation("androidx.lifecycle:lifecycle-viewmodel-compose:2.8.7")
    implementation("androidx.lifecycle:lifecycle-viewmodel-ktx:2.8.7")
    implementation("androidx.compose.material3:material3-window-size-class")
    implementation("com.google.android.gms:play-services-code-scanner:16.1.0")
    implementation("com.google.zxing:core:3.5.4")
    debugImplementation("androidx.compose.ui:ui-tooling")
}
