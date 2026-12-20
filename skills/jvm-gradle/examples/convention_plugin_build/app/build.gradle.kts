plugins {
    id("my.kotlin-conventions")
    application
}

dependencies {
    testImplementation(libs.junit.jupiter)
}

application {
    mainClass.set("com.example.service.MainKt")
}
