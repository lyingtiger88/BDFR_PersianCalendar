package com.bdfr.zurvan.themestudio

import android.content.Context
import android.graphics.BitmapFactory
import android.net.Uri
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.*
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.AddPhotoAlternate
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material.icons.filled.FileDownload
import androidx.compose.material.icons.filled.FileOpen
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import org.json.JSONArray
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.util.zip.ZipEntry
import java.util.zip.ZipInputStream
import java.util.zip.ZipOutputStream
import kotlin.math.atan2
import kotlin.math.hypot
import kotlin.math.roundToInt

private data class Asset(val name: String, val bytes: ByteArray, val bitmap: android.graphics.Bitmap)
private data class Field(val key: String, val title: String, val initial: String)

class ThemeStudioActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = android.graphics.Color.rgb(244, 246, 251)
        window.navigationBarColor = android.graphics.Color.rgb(244, 246, 251)
        window.decorView.systemUiVisibility = 0x2000 or 0x10
        setContent { StudioScreen() }
    }
}

private val fields = listOf(
    Field("background", "پس‌زمینه اصلی", "#F5F6F8"),
    Field("surface", "نوار بالا و پنل‌ها", "#FFFFFF"),
    Field("card", "کارت‌ها", "#FFFFFF"),
    Field("ink", "متن و نوشته‌ها", "#202631"),
    Field("accent", "دکمه‌ها و رنگ تأکیدی", "#9DC7F5"),
    Field("holiday", "روز تعطیل و هشدار", "#D34E5E"),
    Field("weekday0", "شنبه", "#F8DDD4"),
    Field("weekday1", "یکشنبه", "#FFF0C5"),
    Field("weekday2", "دوشنبه", "#DFF0DD"),
    Field("weekday3", "سه‌شنبه", "#D5EFED"),
    Field("weekday4", "چهارشنبه", "#DCE9FB"),
    Field("weekday5", "پنجشنبه", "#E8E0FA"),
    Field("weekday6", "جمعه", "#F8DDE7")
)
private val themes = listOf("windows-light", "azure-glass", "graphite-night", "warm-sand", "zara-pastel", "season-vibe", "elena-mode")
private val presets = mapOf(
    "windows-light" to listOf("#F5F6F8", "#FFFFFF", "#FFFFFF", "#202631", "#3685E6", "#D34E5E"),
    "azure-glass" to listOf("#E8F4FF", "#DDEEFF", "#FFFFFF", "#1D365A", "#338EDC", "#D34E5E"),
    "graphite-night" to listOf("#181E2A", "#293144", "#343E51", "#F2F4FA", "#628FE6", "#EF7285"),
    "warm-sand" to listOf("#FFF4E7", "#F9E7D1", "#FFF9EF", "#533E36", "#C38B5C", "#D66F5E"),
    "zara-pastel" to listOf("#F7F6FC", "#E8E0FA", "#FFFFFF", "#293049", "#789DE8", "#D56B8E"),
    "season-vibe" to listOf("#F0F9EE", "#D9F2DA", "#FFFFFF", "#234132", "#51A88A", "#D34E5E"),
    "elena-mode" to listOf("#F2F5FC", "#E7EEFB", "#FFFFFF", "#263047", "#758DCE", "#CC637B")
)
private val weekdays = listOf("#F8DDD4", "#FFF0C5", "#DFF0DD", "#D5EFED", "#DCE9FB", "#E8E0FA", "#F8DDE7")
private val platforms = listOf("pc" to "ویندوز (PC)", "mobile" to "موبایل (Android)", "both" to "هر دو نسخه")
private val layouts = listOf("soft-wave" to "موج ملایم", "minimal" to "مینیمال", "glass" to "شیشه‌ای", "compact" to "فشرده")
private val rotations = listOf("sequential" to "ترتیبی", "daily" to "روزانه", "random" to "تصادفی روزانه", "monthly" to "ماهانه (شمسی)", "seasonal" to "فصلی (شمسی)")

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun StudioScreen() {
    val ctx = LocalContext.current
    val palette = remember { mutableStateMapOf<String, String>().apply { fields.forEach { put(it.key, it.initial) } } }
    val assets = remember { mutableStateListOf<Asset>() }
    var name by remember { mutableStateOf("تم اختصاصی من") }
    var base by remember { mutableStateOf("windows-light") }
    var platform by remember { mutableStateOf("mobile") }
    var layout by remember { mutableStateOf("soft-wave") }
    var rotation by remember { mutableStateOf("sequential") }
    var active by remember { mutableStateOf("accent") }
    var selectedImage by remember { mutableIntStateOf(-1) }
    var currentColor by remember { mutableStateOf(Color(0xFF3685E6)) }
    var brightness by remember { mutableFloatStateOf(1f) }
    var alert by remember { mutableStateOf<String?>(null) }

    fun chooseColor(key: String) {
        active = key
        currentColor = hexColor(palette[key] ?: "#FFFFFF")
        val hsv = FloatArray(3)
        android.graphics.Color.colorToHSV(currentColor.toArgbInt(), hsv)
        brightness = hsv[2]
    }
    fun applyPreset(id: String) {
        base = id
        val values = presets[id] ?: presets.getValue("windows-light")
        listOf("background", "surface", "card", "ink", "accent", "holiday").forEachIndexed { i, key -> palette[key] = values[i] }
        weekdays.forEachIndexed { i, value -> palette["weekday" + i] = if (id == "zara-pastel") value else fields[6 + i].initial }
        chooseColor(active)
    }
    fun updateColor(value: Color) {
        currentColor = value
        palette[active] = value.toHex()
    }

    val addImages = rememberLauncherForActivityResult(ActivityResultContracts.OpenMultipleDocuments()) { uris ->
        uris.forEach { uri -> runCatching { loadAsset(ctx, uri) }.onSuccess { assets.add(it) }.onFailure { alert = it.message } }
        selectedImage = assets.lastIndex
    }
    val openFile = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) runCatching { readTheme(ctx, uri) }.onSuccess { imported ->
            name = imported.name; base = imported.base; platform = imported.platform; layout = imported.layout; rotation = imported.rotation
            imported.colors.forEach { (k, v) -> palette[k] = v }
            assets.clear(); assets.addAll(imported.assets); selectedImage = assets.lastIndex
            chooseColor("accent"); alert = "تم با موفقیت بارگذاری شد."
        }.onFailure { alert = it.message ?: "فایل تم نامعتبر است." }
    }
    val saveJson = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/json")) { uri ->
        if (uri != null) runCatching { writeJson(ctx, uri, name, base, platform, layout, rotation, palette.toMap()) }
            .onSuccess { alert = "فایل JSON ذخیره شد." }.onFailure { alert = it.message }
    }
    val saveZip = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/zip")) { uri ->
        if (uri != null) runCatching { writeZip(ctx, uri, name, base, platform, layout, rotation, palette.toMap(), assets.toList()) }
            .onSuccess { alert = "بسته ZIP تم ذخیره شد." }.onFailure { alert = it.message }
    }

    MaterialTheme(colorScheme = lightColorScheme(primary = Color(0xFF356EE0), background = Color(0xFFF4F6FB))) {
        Scaffold(topBar = {
            TopAppBar(title = {
                Column {
                    Text("Zurvan Theme Studio", fontWeight = FontWeight.Bold)
                    Text("استودیو طراحی تم زروان", fontSize = 12.sp)
                }
            }, colors = TopAppBarDefaults.topAppBarColors(containerColor = Color(0xFFF4F6FB)))
        }) { padding ->
            Column(Modifier.fillMaxSize().padding(padding).verticalScroll(rememberScrollState()).padding(14.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                CardBlock("نام و مقصد تم", "تنظیمات پایه") {
                    OutlinedTextField(name, { name = it }, Modifier.fillMaxWidth(), label = { Text("نام تم") }, singleLine = true)
                    Text("پلتفرم طراحی", fontWeight = FontWeight.SemiBold)
                    ChoiceChips(platforms, platform) { platform = it }
                    Text("تم پایه", fontWeight = FontWeight.SemiBold)
                    ChoiceChips(themes.map { it to it }, base) { applyPreset(it) }
                    Text("الگو (Template)", fontWeight = FontWeight.SemiBold)
                    ChoiceChips(layouts, layout) { layout = it }
                }
                CardBlock("پالت رنگی عناصر تم", "شش رنگ اصلی و هفت رنگ روزهای هفته") {
                    fields.chunked(2).forEach { pair ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(7.dp)) {
                            pair.forEach { f ->
                                Row(Modifier.weight(1f).clip(RoundedCornerShape(10.dp)).background(if (active == f.key) Color(0xFFEAF0FF) else Color(0xFFF7F8FC)).clickable { chooseColor(f.key) }.padding(7.dp), verticalAlignment = Alignment.CenterVertically) {
                                    Box(Modifier.size(28.dp).clip(RoundedCornerShape(7.dp)).background(hexColor(palette[f.key] ?: f.initial)))
                                    Spacer(Modifier.width(7.dp))
                                    Column {
                                        Text(f.title, fontSize = 11.sp, fontWeight = if (active == f.key) FontWeight.Bold else FontWeight.Normal)
                                        Text(palette[f.key] ?: f.initial, fontSize = 9.sp)
                                    }
                                }
                            }
                            if (pair.size == 1) Spacer(Modifier.weight(1f))
                        }
                    }
                }
                CardBlock("چرخه رنگ و هارمونی", "رنگ فعال: " + (fields.first { it.key == active }.title)) {
                    HueWheel(currentColor, ::updateColor)
                    Text("روشنایی")
                    Slider(brightness, { v ->
                        brightness = v
                        val hsv = FloatArray(3)
                        android.graphics.Color.colorToHSV(currentColor.toArgbInt(), hsv)
                        hsv[2] = v
                        updateColor(Color(android.graphics.Color.HSVToColor(hsv)))
                    }, valueRange = 0f..1f)
                    OutlinedTextField(currentColor.toHex(), { s -> if (s.matches(Regex("^#[0-9a-fA-F]{0,6}$"))) runCatching { updateColor(hexColor(s)) } }, Modifier.fillMaxWidth(), label = { Text("کد HEX") }, singleLine = true)
                    Text("ترکیب رنگی پیشنهادی", fontWeight = FontWeight.SemiBold)
                    LazyRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        itemsIndexed(harmony(currentColor)) { _, c ->
                            Column(Modifier.clickable { updateColor(c) }, horizontalAlignment = Alignment.CenterHorizontally) {
                                Box(Modifier.size(48.dp).clip(RoundedCornerShape(10.dp)).background(c).border(1.dp, Color.LightGray, RoundedCornerShape(10.dp)))
                                Text(c.toHex(), fontSize = 9.sp)
                            }
                        }
                    }
                }
                CardBlock("تصاویر زمینه", "انتخاب چند تصویر، حداکثر ۱۲ مگابایت برای هر تصویر") {
                    if (assets.isEmpty()) Text("بدون تصویر اختصاصی")
                    LazyRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        itemsIndexed(assets) { index, asset ->
                            Column(horizontalAlignment = Alignment.CenterHorizontally) {
                                Image(asset.bitmap.asImageBitmap(), asset.name, Modifier.size(100.dp, 76.dp).clip(RoundedCornerShape(10.dp)).border(if (selectedImage == index) 3.dp else 1.dp, if (selectedImage == index) MaterialTheme.colorScheme.primary else Color.LightGray, RoundedCornerShape(10.dp)).clickable { selectedImage = index })
                                Text(asset.name.takeLast(14), fontSize = 9.sp)
                            }
                        }
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Button(onClick = { addImages.launch(arrayOf("image/jpeg", "image/png", "image/webp")) }) { Icon(Icons.Default.AddPhotoAlternate, null); Text("افزودن تصویر") }
                        OutlinedButton(onClick = { if (selectedImage in assets.indices) assets.removeAt(selectedImage); selectedImage = assets.lastIndex }, enabled = selectedImage in assets.indices) { Icon(Icons.Default.Delete, null); Text("حذف") }
                    }
                    Text("رفتار نمایش تصاویر", fontWeight = FontWeight.SemiBold)
                    ChoiceChips(rotations, rotation) { rotation = it }
                }
                CardBlock("پیش‌نمایش زنده تقویم زروان", "پیش‌نمایش بر اساس مقصد انتخاب‌شده") {
                    val imageIndex = wallpaperIndex(rotation, assets.size)
                    if (platform == "both") Text("پیش‌نمایش دسکتاپ", fontWeight = FontWeight.Bold)
                    if (platform != "mobile") CalendarMock(palette.toMap(), layout, false, assets.getOrNull(imageIndex)?.bitmap)
                    if (platform == "both") Text("پیش‌نمایش موبایل", fontWeight = FontWeight.Bold)
                    if (platform != "pc") CalendarMock(palette.toMap(), layout, true, assets.getOrNull(imageIndex)?.bitmap)
                }
                CardBlock("ذخیره و خروجی تم", "فایل خروجی با نسخه ویندوز سازگار است") {
                    Button(onClick = {
                        if (name.isBlank()) alert = "نام تم را وارد کنید."
                        else if (assets.isEmpty()) saveJson.launch("zurvan-theme.json") else saveZip.launch("zurvan-theme.zip")
                    }, Modifier.fillMaxWidth()) { Icon(Icons.Default.FileDownload, null); Text("ذخیره و خروجی گرفتن") }
                    OutlinedButton(onClick = { openFile.launch(arrayOf("application/json", "application/zip", "application/octet-stream", "*/*")) }, Modifier.fillMaxWidth()) { Icon(Icons.Default.FileOpen, null); Text("باز کردن تم JSON یا ZIP") }
                    OutlinedButton(onClick = { applyPreset("windows-light"); name = "تم اختصاصی من"; assets.clear(); selectedImage = -1 }, Modifier.fillMaxWidth()) { Icon(Icons.Default.Refresh, null); Text("بازنشانی") }
                }
                Spacer(Modifier.height(18.dp))
            }
        }
        if (alert != null) AlertDialog(onDismissRequest = { alert = null }, confirmButton = { TextButton(onClick = { alert = null }) { Text("باشه") } }, title = { Text("استودیو تم زروان") }, text = { Text(alert ?: "") })
    }
}

@Composable
private fun CardBlock(title: String, subtitle: String, body: @Composable ColumnScope.() -> Unit) {
    Card(Modifier.fillMaxWidth(), shape = RoundedCornerShape(17.dp), colors = CardDefaults.cardColors(containerColor = Color.White)) {
        Column(Modifier.padding(13.dp), verticalArrangement = Arrangement.spacedBy(9.dp)) {
            Text(title, fontSize = 17.sp, fontWeight = FontWeight.Bold, color = Color(0xFF273658))
            Text(subtitle, fontSize = 11.sp, color = Color(0xFF68748C))
            body()
        }
    }
}

@Composable
private fun ChoiceChips(items: List<Pair<String, String>>, selected: String, onSelect: (String) -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(3.dp)) {
        items.chunked(2).forEach { row ->
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(5.dp)) {
                row.forEach { (id, label) ->
                    FilterChip(selected == id, { onSelect(id) }, label = { Text(label, fontSize = 10.sp) }, modifier = Modifier.weight(1f))
                }
                if (row.size == 1) Spacer(Modifier.weight(1f))
            }
        }
    }
}

@Composable
private fun HueWheel(color: Color, onChange: (Color) -> Unit) {
    var hue by remember { mutableFloatStateOf(210f) }
    var saturation by remember { mutableFloatStateOf(.5f) }
    LaunchedEffect(color) {
        val hsv = FloatArray(3); android.graphics.Color.colorToHSV(color.toArgbInt(), hsv)
        hue = hsv[0]; saturation = hsv[1]
    }
    Canvas(Modifier.fillMaxWidth().height(220.dp).pointerInput(Unit) {
        detectTapGestures { p ->
            val cx = size.width / 2f; val cy = size.height / 2f
            val dx = p.x - cx; val dy = cy - p.y
            val r = (minOf(size.width, size.height) / 2f - 8).coerceAtLeast(1f)
            hue = ((Math.toDegrees(atan2(dy.toDouble(), dx.toDouble())).toFloat() + 360) % 360)
            saturation = (hypot(dx, dy) / r).coerceIn(0f, 1f)
            onChange(hsvColor(hue, saturation, colorValue(color)))
        }
    }.pointerInput(Unit) {
        detectDragGestures { change, _ ->
            val cx = size.width / 2f; val cy = size.height / 2f
            val dx = change.position.x - cx; val dy = cy - change.position.y
            val r = (minOf(size.width, size.height) / 2f - 8).coerceAtLeast(1f)
            hue = ((Math.toDegrees(atan2(dy.toDouble(), dx.toDouble())).toFloat() + 360) % 360)
            saturation = (hypot(dx, dy) / r).coerceIn(0f, 1f)
            onChange(hsvColor(hue, saturation, colorValue(color)))
        }
    }) {
        val r = minOf(size.width, size.height) / 2f - 8
        val center = Offset(size.width / 2, size.height / 2)
        drawCircle(Brush.sweepGradient(listOf(Color.Red, Color.Yellow, Color.Green, Color.Cyan, Color.Blue, Color.Magenta, Color.Red)), r, center)
        drawCircle(Brush.radialGradient(listOf(Color.White, Color.Transparent), center, r), r, center)
        val angle = Math.toRadians(hue.toDouble())
        val marker = Offset(center.x + kotlin.math.cos(angle).toFloat() * r * saturation, center.y - kotlin.math.sin(angle).toFloat() * r * saturation)
        drawCircle(Color.White, 10.dp.toPx(), marker)
        drawCircle(Color.DarkGray, 7.dp.toPx(), marker, style = androidx.compose.ui.graphics.drawscope.Stroke(2.dp.toPx()))
    }
}

@Composable
private fun CalendarMock(colors: Map<String, String>, layout: String, mobile: Boolean, wallpaper: android.graphics.Bitmap?) {
    val ink = hexColor(colors["ink"] ?: "#202631")
    val shape = if (layout == "compact") 7.dp else 15.dp
    Column(Modifier.fillMaxWidth().clip(RoundedCornerShape(shape)).background(hexColor(colors["background"] ?: "#F5F6F8")).padding(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        if (wallpaper != null) Image(wallpaper.asImageBitmap(), null, Modifier.fillMaxWidth().height(if (mobile) 65.dp else 95.dp).clip(RoundedCornerShape(shape)))
        Column(Modifier.fillMaxWidth().clip(RoundedCornerShape(shape)).background(hexColor(colors["surface"] ?: "#FFFFFF")).padding(10.dp), horizontalAlignment = Alignment.CenterHorizontally) {
            Text("تقویم زروان", color = ink, fontWeight = FontWeight.Bold, fontSize = if (mobile) 14.sp else 20.sp)
            Text("فروردین ۱۴۰۵", color = ink, fontSize = 12.sp)
        }
        val days = listOf("ش", "ی", "د", "س", "چ", "پ", "ج")
        Row(horizontalArrangement = Arrangement.spacedBy(2.dp)) {
            days.forEachIndexed { i, day -> Box(Modifier.weight(1f).background(hexColor(colors["weekday" + i] ?: "#EEEEEE"), RoundedCornerShape(4.dp)).padding(vertical = 5.dp), contentAlignment = Alignment.Center) { Text(day, color = ink, fontSize = 9.sp) } }
        }
        repeat(4) { week ->
            Row(horizontalArrangement = Arrangement.spacedBy(2.dp)) {
                days.forEachIndexed { i, _ ->
                    val holiday = i == 6 && week == 2
                    Box(Modifier.weight(1f).then(if (holiday) Modifier.border(2.dp, hexColor(colors["holiday"] ?: "#D34E5E"), RoundedCornerShape(4.dp)) else Modifier).background(hexColor(colors["weekday" + i] ?: "#EEEEEE"), RoundedCornerShape(if (layout == "glass") 10.dp else 4.dp)).padding(vertical = if (mobile) 7.dp else 11.dp), contentAlignment = Alignment.Center) {
                        Text((week * 7 + i + 1).toString(), color = ink, fontSize = 9.sp)
                    }
                }
            }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            Box(Modifier.weight(1f).background(hexColor(colors["accent"] ?: "#3685E6"), RoundedCornerShape(7.dp)).padding(9.dp), contentAlignment = Alignment.Center) { Text("+ رویداد جدید", color = Color.White, fontSize = 10.sp) }
            Box(Modifier.weight(1f).background(hexColor(colors["card"] ?: "#FFFFFF"), RoundedCornerShape(7.dp)).padding(9.dp), contentAlignment = Alignment.Center) { Text("جلسه تیم طراحی", color = ink, fontSize = 10.sp) }
        }
    }
}

private data class Imported(val name: String, val base: String, val platform: String, val layout: String, val rotation: String, val colors: Map<String, String>, val assets: List<Asset>)
private fun loadAsset(context: Context, uri: Uri): Asset {
    val bytes = context.contentResolver.openInputStream(uri)?.use { input ->
        val out = ByteArrayOutputStream(); val buffer = ByteArray(8192); var total = 0
        while (true) { val n = input.read(buffer); if (n < 0) break; total += n; require(total <= 12_000_000) { "حجم تصویر باید حداکثر ۱۲ مگابایت باشد." }; out.write(buffer, 0, n) }
        out.toByteArray()
    } ?: error("فایل تصویر قابل خواندن نیست.")
    val bitmap = BitmapFactory.decodeByteArray(bytes, 0, bytes.size) ?: error("تصویر نامعتبر است.")
    return Asset(uri.lastPathSegment?.substringAfterLast('/')?.takeLast(80) ?: "wallpaper.jpg", bytes, bitmap)
}
private fun readTheme(context: Context, uri: Uri): Imported {
    val bytes = context.contentResolver.openInputStream(uri)?.use { readBounded(it, 16 * 1024 * 1024) } ?: error("فایل قابل خواندن نیست.")
    require(bytes.size <= 16 * 1024 * 1024) { "بسته بیش از حد بزرگ است." }
    val entries = linkedMapOf<String, ByteArray>()
    val zipped = bytes.size > 3 && bytes[0] == 0x50.toByte() && bytes[1] == 0x4B.toByte()
    val raw: ByteArray
    if (zipped) {
        ZipInputStream(bytes.inputStream()).use { zip ->
            var count = 0
            while (true) {
                val entry = zip.nextEntry ?: break
                require(++count <= 101 && !entry.isDirectory && !entry.name.startsWith("/") && !entry.name.contains("\\") && entry.name.split('/').none { it == ".." }) { "ساختار ZIP نامعتبر است." }
                val data = readBounded(zip, if (entry.name == "theme.json") 128_000 else 12_000_000)
                if (entry.name == "theme.json" || entry.name.matches(Regex("(wallpapers/background-\\d{3}|wallpaper)\\.(jpg|jpeg|png|webp)", RegexOption.IGNORE_CASE))) entries[entry.name] = data
                zip.closeEntry()
            }
        }
        raw = entries["theme.json"] ?: error("theme.json پیدا نشد.")
    } else raw = bytes
    require(raw.size <= 128_000) { "فایل تنظیمات تم بیش از حد بزرگ است." }
    val json = JSONObject(String(raw, Charsets.UTF_8))
    require(json.optInt("schemaVersion") == 1 && json.optString("format") == "zurvan-android-theme") { "فرمت تم پشتیبانی نمی‌شود." }
    val base = json.optString("themeId"); require(base in themes) { "تم پایه ناشناخته است." }
    val name = json.optString("name").take(80); require(name.isNotBlank()) { "نام تم خالی است." }
    val obj = json.getJSONObject("colors")
    val palette = fields.associate { f ->
        val value = obj.optString(f.key)
        require(value.matches(Regex("^#[0-9a-fA-F]{6}$"))) { "رنگ ناقص یا نامعتبر: " + f.key }
        f.key to value.uppercase()
    }
    val array = json.optJSONArray("wallpapers")
    val paths = if (array != null && array.length() > 0) (0 until array.length()).map { array.getJSONObject(it).getString("file") } else {
        val file = json.optJSONObject("wallpaper")?.optString("file")
        if (file.isNullOrBlank()) emptyList() else listOf(file)
    }
    require(paths.size <= 100 && (paths.isEmpty() || zipped)) { "بسته تصویر نامعتبر است." }
    val images = paths.map { path ->
        require(path.matches(Regex("^(wallpapers/background-\\d{3}|wallpaper)\\.(jpg|jpeg|png|webp)", RegexOption.IGNORE_CASE))) { "مسیر تصویر نامعتبر است." }
        val data = entries[path] ?: error("تصویر در بسته نیست: " + path)
        val bitmap = BitmapFactory.decodeByteArray(data, 0, data.size) ?: error("تصویر قابل بازکردن نیست.")
        Asset(path.substringAfterLast('/'), data, bitmap)
    }
    fun option(key: String, allowed: List<String>, fallback: String) = json.optString(key, fallback).takeIf { it in allowed } ?: fallback
    return Imported(name, base, option("platform", platforms.map { it.first }, "both"), option("template", layouts.map { it.first }, "soft-wave"), option("rotation", rotations.map { it.first }, "sequential"), palette, images)
}
private fun themeJson(name: String, base: String, platform: String, layout: String, rotation: String, colors: Map<String, String>, files: List<String>) = JSONObject().apply {
    put("schemaVersion", 1); put("format", "zurvan-android-theme"); put("name", name.trim()); put("themeId", base)
    put("colors", JSONObject().apply { fields.forEach { put(it.key, colors[it.key] ?: it.initial) } })
    put("platform", platform); put("template", layout); put("rotation", rotation)
    val arr = JSONArray(); files.forEach { arr.put(JSONObject().put("file", it).put("fit", "cover")) }; put("wallpapers", arr)
    if (files.isNotEmpty()) put("wallpaper", JSONObject().put("file", files.first()).put("fit", "cover"))
}
private fun writeJson(ctx: Context, uri: Uri, name: String, base: String, platform: String, layout: String, rotation: String, colors: Map<String, String>) {
    val json = themeJson(name, base, platform, layout, rotation, colors, emptyList())
    ctx.contentResolver.openOutputStream(uri)?.use { it.write(json.toString(2).toByteArray()) } ?: error("ساخت فایل خروجی ناموفق بود.")
}
private fun writeZip(ctx: Context, uri: Uri, name: String, base: String, platform: String, layout: String, rotation: String, colors: Map<String, String>, assets: List<Asset>) {
    val paths = assets.mapIndexed { i, asset -> "wallpapers/background-" + (i + 1).toString().padStart(3, '0') + "." + asset.name.substringAfterLast('.', "jpg").lowercase() }
    val json = themeJson(name, base, platform, layout, rotation, colors, paths)
    ctx.contentResolver.openOutputStream(uri)?.use { output ->
        ZipOutputStream(output).use { zip ->
            zip.putNextEntry(ZipEntry("theme.json")); zip.write(json.toString(2).toByteArray()); zip.closeEntry()
            assets.forEachIndexed { i, asset -> zip.putNextEntry(ZipEntry(paths[i])); zip.write(asset.bytes); zip.closeEntry() }
        }
    } ?: error("ساخت فایل ZIP ناموفق بود.")
}
private fun wallpaperIndex(rotation: String, count: Int): Int {
    if (count == 0) return -1
    val now = java.util.Calendar.getInstance()
    return when (rotation) {
        "daily" -> (now.get(java.util.Calendar.DAY_OF_MONTH) - 1) % count
        "random" -> (now.get(java.util.Calendar.DAY_OF_YEAR) * 31 + now.get(java.util.Calendar.YEAR)) % count
        "monthly" -> now.get(java.util.Calendar.MONTH) % count
        "seasonal" -> (now.get(java.util.Calendar.MONTH) / 3) % count
        else -> 0
    }
}
private fun hexColor(s: String) = runCatching { Color(android.graphics.Color.parseColor(s)) }.getOrDefault(Color.White)
private fun Color.toArgbInt() = android.graphics.Color.rgb((red * 255).roundToInt(), (green * 255).roundToInt(), (blue * 255).roundToInt())
private fun Color.toHex() = "#%02X%02X%02X".format((red * 255).roundToInt(), (green * 255).roundToInt(), (blue * 255).roundToInt())
private fun hsvColor(h: Float, s: Float, v: Float) = Color(android.graphics.Color.HSVToColor(floatArrayOf(h, s, v)))
private fun harmony(color: Color): List<Color> {
    val hsv = FloatArray(3); android.graphics.Color.colorToHSV(color.toArgbInt(), hsv)
    return listOf(-30f, 0f, 30f, 120f, 180f, 240f).map { hsvColor((hsv[0] + it + 360) % 360, hsv[1], hsv[2]) }
}
private fun colorValue(color: Color): Float {
    val hsv = FloatArray(3)
    android.graphics.Color.colorToHSV(color.toArgbInt(), hsv)
    return hsv[2]
}

private fun readBounded(input: java.io.InputStream, limit: Int): ByteArray {
    val out = ByteArrayOutputStream()
    val buffer = ByteArray(8192)
    var total = 0
    while (true) {
        val count = input.read(buffer)
        if (count < 0) break
        total += count
        require(total <= limit) { "حجم فایل از حد مجاز بیشتر است." }
        out.write(buffer, 0, count)
    }
    return out.toByteArray()
}
