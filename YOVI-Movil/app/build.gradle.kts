plugins { id("com.android.application") }

android {
    namespace = "pe.yovi.market"
    compileSdk = 37
    defaultConfig {
        applicationId = "pe.yovi.market"
        minSdk = 26
        targetSdk = 36
        versionCode = 1
        versionName = "0.1.0"
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}
