package com.bdfr.zurvan

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.rotate
import androidx.compose.ui.graphics.nativeCanvas
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.graphics.drawscope.drawIntoCanvas
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import kotlinx.coroutines.delay
import java.time.LocalTime
import kotlin.math.cos
import kotlin.math.sin

internal enum class ZurvanNumeralStyle(val title: String) {
    KHWARAZMI("خوارزمی"), PAHLAVI("پهلوی"), CUNEIFORM("میخی"), ROMAN("رومی")
}

private fun clockNumerals(style: ZurvanNumeralStyle): List<String> = when (style) {
    ZurvanNumeralStyle.ROMAN -> listOf("XII","I","II","III","IV","V","VI","VII","VIII","IX","X","XI")
    ZurvanNumeralStyle.PAHLAVI -> listOf("𐭠","𐭡","𐭢","𐭣","𐭤","𐭥","𐭦","𐭧","𐭨","𐭩","𐭪","𐭫")
    ZurvanNumeralStyle.CUNEIFORM -> listOf("𒐕","𒐖","𒐗","𒐘","𒐙","𒐚","𒐛","𒐜","𒐝","𒐞","𒐟","𒐠")
    ZurvanNumeralStyle.KHWARAZMI -> listOf("۱۲","۱","۲","۳","۴","۵","۶","۷","۸","۹","۱۰","۱۱")
}

internal enum class ZurvanAnalogFrame(val title: String, val rim: androidx.compose.ui.graphics.Color, val dial: androidx.compose.ui.graphics.Color, val ink: androidx.compose.ui.graphics.Color) {
    ANCIENT("زروان باستان", androidx.compose.ui.graphics.Color(0xFFA88735), androidx.compose.ui.graphics.Color(0xFFFFF4D1), androidx.compose.ui.graphics.Color(0xFF252019)),
    TURQUOISE("فیروزه پارسی", androidx.compose.ui.graphics.Color(0xFF008B95), androidx.compose.ui.graphics.Color(0xFFFFF4D9), androidx.compose.ui.graphics.Color(0xFF075259)),
    SIMIN("سیمین", androidx.compose.ui.graphics.Color(0xFFAAB2BC), androidx.compose.ui.graphics.Color(0xFFF0F2F4), androidx.compose.ui.graphics.Color(0xFF424A52)),
    SEPEHR("سپهر", androidx.compose.ui.graphics.Color(0xFFCDA64E), androidx.compose.ui.graphics.Color(0xFF091635), androidx.compose.ui.graphics.Color(0xFFE8C472)),
    AMBER("کهربا", androidx.compose.ui.graphics.Color(0xFF804324), androidx.compose.ui.graphics.Color(0xFFEFDCB7), androidx.compose.ui.graphics.Color(0xFF523019))
}

private data class ClockAppearance(val digital: Boolean, val numeral: ZurvanNumeralStyle, val frame: ZurvanAnalogFrame, val theme: ZurvanDigitalClockTheme)

@Composable
private fun rememberClockAppearance(): Pair<ClockAppearance, (ClockAppearance) -> Unit> {
    val context = LocalContext.current
    val prefs = remember(context) { context.getSharedPreferences("zurvan_clock_preferences", android.content.Context.MODE_PRIVATE) }
    fun read() = ClockAppearance(
        prefs.getBoolean("digital", false),
        ZurvanNumeralStyle.entries.firstOrNull { it.name == prefs.getString("numeral_style", "") } ?: ZurvanNumeralStyle.KHWARAZMI,
        ZurvanAnalogFrame.entries.firstOrNull { it.name == prefs.getString("analog_frame", "") } ?: ZurvanAnalogFrame.ANCIENT,
        ZurvanDigitalClockTheme.entries.firstOrNull { it.name == prefs.getString("digital_theme", "") } ?: ZurvanDigitalClockTheme.COSMIC_GOLD
    )
    var current by remember(prefs) { mutableStateOf(read()) }
    DisposableEffect(prefs) {
        val listener = android.content.SharedPreferences.OnSharedPreferenceChangeListener { _, _ -> current = read() }
        prefs.registerOnSharedPreferenceChangeListener(listener)
        onDispose { prefs.unregisterOnSharedPreferenceChangeListener(listener) }
    }
    return current to { value ->
        current = value
        prefs.edit().putBoolean("digital", value.digital).putString("numeral_style", value.numeral.name)
            .putString("analog_frame", value.frame.name).putString("digital_theme", value.theme.name).apply()
    }
}

@Composable
internal fun ZurvanClockAppearanceSettings() {
    val (current, save) = rememberClockAppearance()
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        FilterChip(selected = !current.digital, onClick = { save(current.copy(digital = false)) }, label = { Text("آنالوگ") })
        FilterChip(selected = current.digital, onClick = { save(current.copy(digital = true)) }, label = { Text("دیجیتال") })
    }
    if (current.digital) {
        ZurvanDigitalClockFace(current.theme, LocalTime.of(10, 8), Modifier.size(210.dp))
        ZurvanDigitalClockTheme.entries.forEach { theme ->
            Row(verticalAlignment = Alignment.CenterVertically) {
                RadioButton(selected = theme == current.theme, onClick = { save(current.copy(theme = theme)) })
                Text(theme.title)
            }
        }
    } else {
        Text("انتخاب قاب ساعت")
        ZurvanAnalogFrame.entries.toList().chunked(2).forEach { pair ->
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                pair.forEach { frame ->
                    OutlinedButton(onClick = { save(current.copy(frame = frame)) }, modifier = Modifier.weight(1f)) {
                        Column(horizontalAlignment = Alignment.CenterHorizontally) {
                            AnalogClockFace(frame, current.numeral, LocalTime.of(10, 8), Modifier.size(100.dp))
                            Text((if (current.frame == frame) "✓ " else "") + frame.title)
                        }
                    }
                }
            }
        }
        if (current.frame == ZurvanAnalogFrame.ANCIENT) {
        Text("سبک شمارگان")
        ZurvanNumeralStyle.entries.forEach { style ->
            Row(verticalAlignment = Alignment.CenterVertically) {
                RadioButton(selected = style == current.numeral, onClick = { save(current.copy(numeral = style)) })
                Text(style.title)
            }
        }
        }
    }
}

@Composable
fun ZurvanCalendarClock(modifier: Modifier = Modifier) {
    val (appearance, _) = rememberClockAppearance()
    var now by remember { mutableStateOf(LocalTime.now()) }
    LaunchedEffect(Unit) {
        while (true) { now = LocalTime.now(); delay(250) }
    }
    Column(modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        if (appearance.digital) ZurvanDigitalClockFace(appearance.theme, now, Modifier.size(270.dp))
        else AnalogClockFace(appearance.frame, appearance.numeral, now, Modifier.size(204.dp))
    }
}

@Composable
private fun AnalogClockFace(frame: ZurvanAnalogFrame, numeralStyle: ZurvanNumeralStyle, now: LocalTime, modifier: Modifier) {
    val context = LocalContext.current
    val filename = when (frame) {
        ZurvanAnalogFrame.ANCIENT -> "zurvan-clock-face.png"
        ZurvanAnalogFrame.TURQUOISE -> "persian-turquoise.png"
        ZurvanAnalogFrame.SIMIN -> "simin.png"
        ZurvanAnalogFrame.SEPEHR -> "sepehr.png"
        ZurvanAnalogFrame.AMBER -> "amber.png"
    }
    val bitmap = remember(context, filename) {
        runCatching {
            context.assets.open(filename).use { stream ->
                android.graphics.BitmapFactory.decodeStream(stream,
                    null, android.graphics.BitmapFactory.Options().apply { inSampleSize = 2 })?.asImageBitmap()
            }
        }.getOrNull()
    }
    Box(modifier, contentAlignment = Alignment.Center) {
        if (bitmap != null) Image(bitmap, contentDescription = frame.title,
            modifier = Modifier.fillMaxSize(), contentScale = ContentScale.Fit)
        Canvas(Modifier.fillMaxSize()) {
            val c = Offset(size.width / 2f, size.height / 2f)
            val r = size.minDimension * .46f
            val foreground = frame.ink
            val accent = frame.rim
            if (bitmap == null) {
                drawCircle(frame.rim, radius = r, center = c)
                drawCircle(frame.dial, radius = r * .88f, center = c)
                repeat(60) { i ->
                    rotate(i * 6f, pivot = c) {
                        drawLine(frame.ink, Offset(c.x, c.y-r*.84f),
                            Offset(c.x, c.y-r*(if(i%5==0) .77f else .81f)),
                            strokeWidth = (if(i%5==0) 1.8.dp else .65.dp).toPx())
                    }
                }
            }
            if (frame == ZurvanAnalogFrame.ANCIENT || bitmap == null) {
                val paint = android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG).apply {
                    color = foreground.toArgb()
                    textSize = size.minDimension * if (numeralStyle == ZurvanNumeralStyle.ROMAN) .053f else .066f
                    textAlign = android.graphics.Paint.Align.CENTER
                    typeface = android.graphics.Typeface.create("serif", android.graphics.Typeface.NORMAL)
                }
                drawIntoCanvas { canvas ->
                    clockNumerals(numeralStyle).forEachIndexed { i, value ->
                        val angle = Math.toRadians(i * 30.0 - 90.0)
                        val x = c.x + cos(angle).toFloat() * size.minDimension * .347f
                        val y = c.y + sin(angle).toFloat() * size.minDimension * .347f + paint.textSize * .34f
                        canvas.nativeCanvas.drawText(value, x, y, paint)
                    }
                }
            }
                fun hand(angle: Double, length: Float, thickness: Float, color: androidx.compose.ui.graphics.Color) {
                    val a = Math.toRadians(angle - 90.0)
                    drawLine(
                        color = color,
                        start = c,
                        end = Offset(c.x + cos(a).toFloat() * length, c.y + sin(a).toFloat() * length),
                        strokeWidth = thickness,
                        cap = androidx.compose.ui.graphics.StrokeCap.Round
                    )
                }
                hand((now.hour % 12 + now.minute / 60.0) * 30.0, size.minDimension * .20625f, size.minDimension * .021875f, foreground)
                hand((now.minute + now.second / 60.0) * 6.0, size.minDimension * .29375f, size.minDimension * .0140625f, foreground)
                hand((now.second + now.nano / 1_000_000_000.0) * 6.0, size.minDimension * .35f, size.minDimension * .00625f, androidx.compose.ui.graphics.Color(0xFFBE4C42))
                drawCircle(foreground, size.minDimension * .021875f, c)
            }
    }
}
