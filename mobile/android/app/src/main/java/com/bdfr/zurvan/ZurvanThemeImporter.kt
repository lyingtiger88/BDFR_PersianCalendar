package com.bdfr.zurvan

import android.content.Context
import android.graphics.BitmapFactory
import java.io.InputStream
import java.io.ByteArrayOutputStream
import java.util.UUID
import android.net.Uri
import org.json.JSONObject
import java.io.File
import java.io.FileOutputStream
import java.util.zip.ZipInputStream

/** Imports Theme Studio JSON/ZIP with explicit limits and no arbitrary ZIP extraction. */
object ZurvanThemeImporter {
    private val colorKeys = setOf("background","surface","card","ink","accent","holiday") +
        (0..6).map { "weekday$it" }
    data class Imported(val name: String, val baseTheme: String, val colors: Map<String,String>, val wallpaper: String?)

    private fun readLimited(stream: InputStream, limit: Int): ByteArray {
        val out = ByteArrayOutputStream(minOf(limit, 8192))
        val buffer = ByteArray(8192)
        var total = 0
        while (true) {
            val count = stream.read(buffer)
            if (count < 0) break
            require(count <= limit - total) { "حجم فایل بیش از حد مجاز است." }
            out.write(buffer, 0, count)
            total += count
        }
        return out.toByteArray()
    }

    fun import(context: Context, uri: Uri): Imported {
        val maxArchive = 16 * 1024 * 1024
        val bytes = context.contentResolver.openInputStream(uri)?.use { stream ->
            readLimited(stream, maxArchive)
        } ?: error("فایل قابل خواندن نیست.")
        val isZip = bytes.size > 4 && bytes[0] == 0x50.toByte() && bytes[1] == 0x4B.toByte()
        var rawJson: ByteArray? = null
        var rawImage: ByteArray? = null
        var imageName: String? = null
        if (isZip) {
            ZipInputStream(bytes.inputStream()).use { zip ->
                var count = 0
                var total = 0
                val seen = mutableSetOf<String>()
                while (true) {
                    val entry = zip.nextEntry ?: break
                    require(++count <= 8) { "تعداد فایل‌های بسته بیش از حد مجاز است." }
                    require(!entry.isDirectory && seen.add(entry.name.lowercase())) { "فایل تکراری یا مسیر نامعتبر است." }
                    val isJson = entry.name == "theme.json"
                    val isImage = entry.name.matches(Regex("wallpaper\\.(jpg|jpeg|png|webp)", RegexOption.IGNORE_CASE))
                    require(isJson || isImage) { "فایل ناشناخته در بسته." }
                    require(!isImage || rawImage == null) { "بسته فقط یک تصویر می‌پذیرد." }
                    val limit = minOf(if (isJson) 127_999 else 12_000_000, maxArchive - total)
                    require(limit > 0 && (entry.size < 0 || entry.size <= limit.toLong())) { "حجم فایل درون بسته بیش از حد است." }
                    val content = readLimited(zip, limit)
                    total += content.size
                    if (isJson) rawJson = content
                    else {
                        rawImage = content
                        imageName = entry.name
                    }
                    zip.closeEntry()
                }
            }
        } else rawJson = bytes
        val raw = rawJson ?: error("فایل theme.json یافت نشد.")
        require(raw.size < 128_000) { "فایل تنظیمات تم بیش از حد بزرگ است." }
        val json = JSONObject(String(raw, Charsets.UTF_8))
        require(json.optInt("schemaVersion") == 1 && json.optString("format") == "zurvan-android-theme") { "فرمت تم پشتیبانی نمی‌شود." }
        val baseTheme = json.optString("themeId")
        require(ZurvanThemes.presets.any { it.id == baseTheme }) { "تم پایه ناشناخته است." }
        val name = json.optString("name").take(80)
        require(name.isNotBlank()) { "نام تم خالی است." }
        val obj = json.getJSONObject("colors")
        val colors = mutableMapOf<String,String>()
        for (key in colorKeys) {
            if (obj.has(key)) {
                val hex = obj.getString(key)
                require(hex.matches(Regex("^#[0-9a-fA-F]{6}$"))) { "رنگ نامعتبر: $key" }
                colors[key] = hex.uppercase()
            }
        }
        val described = json.optJSONObject("wallpaper")?.optString("file")
        if (described != null) require(isZip && described == imageName && rawImage != null) { "تصویر اعلام‌شده در بسته موجود نیست." }
        val imageBytes = rawImage
        val wallpaperPath = if (described != null && imageBytes != null) {
            val directory = File(context.filesDir, "zurvan_themes").apply { mkdirs() }
            val ext = described.substringAfterLast('.').lowercase()
            val options = BitmapFactory.Options().apply { inJustDecodeBounds = true }
            BitmapFactory.decodeByteArray(imageBytes, 0, imageBytes.size, options)
            require(options.outWidth in 1..8192 && options.outHeight in 1..8192 &&
                options.outWidth.toLong() * options.outHeight <= 24_000_000L) { "ابعاد تصویر نامعتبر است." }
            val expectedMime = when (ext) {
                "jpg", "jpeg" -> "image/jpeg"
                "png" -> "image/png"
                "webp" -> "image/webp"
                else -> error("فرمت تصویر نامعتبر است.")
            }
            require(options.outMimeType == expectedMime) { "نوع واقعی تصویر با نام فایل سازگار نیست." }
            val file = File(directory, "imported_wallpaper_${UUID.randomUUID()}.$ext")
            try {
                FileOutputStream(file).use { it.write(imageBytes) }
            } catch (failure: Exception) {
                file.delete()
                throw failure
            }
            file.absolutePath
        } else null
        val prefs = context.getSharedPreferences("zurvan_appearance", Context.MODE_PRIVATE)
        prefs.edit().apply {
            putString("theme", baseTheme)
            colorKeys.forEach { key ->
                val value = colors[key]
                if (key.startsWith("weekday")) {
                    val index = key.removePrefix("weekday")
                    if (value != null) putString("weekday.$baseTheme.$index", value)
                } else if (value != null) putString("color.$baseTheme.$key", value)
            }
            putString("installed_theme_name", name)
            if (wallpaperPath == null) remove("wallpaper") else putString("wallpaper", wallpaperPath)
        }.apply()
        return Imported(name, baseTheme, colors, wallpaperPath)
    }
}
