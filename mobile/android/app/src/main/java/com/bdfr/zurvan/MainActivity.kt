package com.bdfr.zurvan

import android.Manifest
import android.content.Context
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.gestures.detectHorizontalDragGestures
import androidx.compose.foundation.gestures.detectDragGesturesAfterLongPress
import androidx.compose.ui.layout.onSizeChanged
import androidx.compose.foundation.background
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.horizontalScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items as gridItems
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.LayoutDirection
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning
import com.google.mlkit.vision.barcode.common.Barcode
import java.security.SecureRandom
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class MainActivity : ComponentActivity() {
    private var lastForegroundClaimElapsed: Long = 0L

    override fun onResume() {
        super.onResume()
        val now = android.os.SystemClock.elapsedRealtime()
        if (lastForegroundClaimElapsed != 0L &&
            now - lastForegroundClaimElapsed < 5 * 60_000L) return
        lastForegroundClaimElapsed = now
        ZurvanAchievementTracker.record(this, "app_open")
        lifecycleScope.launch(Dispatchers.IO) {
            runCatching { ZurvanXpClient(this@MainActivity).claimOpen() }
            runCatching { ZurvanAchievementTracker.flush(this@MainActivity) }
        }
    }

    private val notificationPermissionLauncher =
        registerForActivityResult(
            ActivityResultContracts.RequestPermission()
        ) { }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // Preserve the transparent pixels of the Activity so Android can composite
        // the previously visible app beneath Liquid Glass surfaces.
        window.setBackgroundDrawable(android.graphics.drawable.ColorDrawable(android.graphics.Color.TRANSPARENT))
        window.clearFlags(android.view.WindowManager.LayoutParams.FLAG_DIM_BEHIND)
        ZurvanBuiltInOccasions.reload(this)
        lifecycleScope.launch {
            runCatching { ZurvanOccasionDatabase.update(this@MainActivity, AndroidCalendarEngine.currentPersianYearMonth().first) }
                .onSuccess { ZurvanBuiltInOccasions.reload(this@MainActivity) }
        }
        ZurvanPlanExpirySchedule.register(this)
        ZarrCalendarSyncScheduler.ensureScheduled(this)
        if (
            Build.VERSION.SDK_INT >=
                Build.VERSION_CODES.TIRAMISU &&
            checkSelfPermission(
                Manifest.permission.POST_NOTIFICATIONS
            ) != PackageManager.PERMISSION_GRANTED
        ) {
            notificationPermissionLauncher.launch(
                Manifest.permission.POST_NOTIFICATIONS
            )
        }

        setContent {
            ZurvanThemes.Apply(this@MainActivity) {
                val glassEnabled = ZurvanThemes.active.current.id == "liquid-glass"
                SideEffect {
                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                        if (glassEnabled) {
                            window.addFlags(android.view.WindowManager.LayoutParams.FLAG_BLUR_BEHIND)
                            val attrs = window.attributes
                            attrs.setBlurBehindRadius(24)
                            window.attributes = attrs
                        } else {
                            window.clearFlags(android.view.WindowManager.LayoutParams.FLAG_BLUR_BEHIND)
                        }
                    }
                }
                val appViewModel: ZurvanViewModel = viewModel()
                val deskViewModel: ZurvanDeskViewModel = viewModel()
                LaunchedEffect(Unit) { appViewModel.purgeExpiredPlans() }

                ZurvanMobileShell(
                    appViewModel = appViewModel,
                    deskViewModel = deskViewModel
                )
            }
        }
    }
}

private enum class ZurvanTab(
    val label: String
) {
    Calendar("تقویم"),
    Desk("زروان دسک"),
    Plans("برنامه‌ها"),
    Occasions("مناسبت‌ها"),
    Reminders("یادآورها"),
    Companion("همراه"),
    Settings("تنظیمات")
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun ZurvanMobileShell(
    appViewModel: ZurvanViewModel,
    deskViewModel: ZurvanDeskViewModel
) {
    val context = LocalContext.current
    var licenseRevision by remember { mutableIntStateOf(0) }
    val entitlement = remember(licenseRevision) { ZurvanTrialPolicy.evaluate(context) }
    val licensed = entitlement.canWrite || ZurvanAccountEntitlement.canWrite
    LaunchedEffect(context) {
        val client = ZurvanXpClient(context)
        while (true) {
            runCatching { client.refreshDeviceTrial() }
            if (client.signedInEmail != null) {
                runCatching { client.refreshEntitlement() }
                    .onFailure { ZurvanAccountEntitlement.canWrite = false }
            } else {
                ZurvanAccountEntitlement.canWrite = false
            }
            licenseRevision++
            kotlinx.coroutines.delay(10 * 60_000L)
        }
    }
    var unlocked by remember { mutableStateOf(!ZurvanAppLock.enabled(context)) }
    var unlockInput by remember { mutableStateOf("") }
    var unlockMessage by remember { mutableStateOf("") }
    if (!unlocked) {
        Column(
            modifier = Modifier.fillMaxSize().padding(24.dp),
            verticalArrangement = Arrangement.Center,
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Text("زروان قفل است", style = MaterialTheme.typography.headlineMedium)
            OutlinedTextField(
                value = unlockInput,
                onValueChange = { unlockInput = it },
                label = { Text("رمز ورود برنامه") },
                visualTransformation = androidx.compose.ui.text.input.PasswordVisualTransformation()
            )
            Button(onClick = {
                if (ZurvanAppLock.check(context, unlockInput)) {
                    unlocked = true
                    unlockInput = ""
                    unlockMessage = ""
                } else unlockMessage = "رمز اشتباه است."
            }) { Text("باز کردن برنامه") }
            Text(unlockMessage)
        }
        return
    }
    var appLanguage by remember { mutableStateOf(ZurvanLanguages.load(context)) }
    val localePrefs = remember(context) { context.getSharedPreferences("zurvan_locale", Context.MODE_PRIVATE) }
    DisposableEffect(localePrefs) {
        val listener = android.content.SharedPreferences.OnSharedPreferenceChangeListener { _, key ->
            if (key == "language") appLanguage = ZurvanLanguages.load(context)
        }
        localePrefs.registerOnSharedPreferenceChangeListener(listener)
        onDispose { localePrefs.unregisterOnSharedPreferenceChangeListener(listener) }
    }
    var visibleTabs by remember { mutableStateOf(ZurvanTabConfig.load(context)) }
    var selected by remember { mutableStateOf(ZurvanTab.Calendar) }
    LaunchedEffect(selected) {
        val section = when (selected) {
            ZurvanTab.Calendar -> "calendar"
            ZurvanTab.Plans -> "plans"
            ZurvanTab.Occasions -> "occasions"
            ZurvanTab.Reminders -> "reminders"
            ZurvanTab.Desk -> "desk"
            ZurvanTab.Settings -> "settings"
            else -> null
        }
        if (section != null) ZurvanAchievementTracker.record(context, "explore", section)
    }
    LaunchedEffect(licensed) { /* Navigation remains available in read-only mode. */ }

    val uiPreferences by appViewModel
        .uiPreferences
        .collectAsStateWithLifecycle()

    CompositionLocalProvider(
        ZurvanLanguages.current provides appLanguage,
        ZurvanTabConfig.visible provides visibleTabs,
        ZurvanTabConfig.update provides { requested ->
            visibleTabs = ZurvanTabConfig.save(context, requested)
            if (selected.name !in visibleTabs) selected = ZurvanTab.Settings
        },
        ZurvanTabConfig.open provides { name ->
            ZurvanTab.entries.firstOrNull { it.name == name }?.let { destination ->
                selected = destination
            }
        }
    ) {
    MaterialTheme(
        shapes = Shapes(
            extraSmall = RoundedCornerShape(uiPreferences.cornerRadius.dp),
            small = RoundedCornerShape(uiPreferences.cornerRadius.dp),
            medium = RoundedCornerShape(uiPreferences.cornerRadius.dp),
            large = RoundedCornerShape(uiPreferences.cornerRadius.dp),
            extraLarge = RoundedCornerShape(uiPreferences.cornerRadius.dp)
        )
    ) {
    BoxWithConstraints(
        modifier = Modifier.fillMaxSize()
    ) {
        ZurvanThemes.Wallpaper(modifier = Modifier.fillMaxSize())
        val liquidGlass = ZurvanThemes.active.current.id == "liquid-glass"
        val wide = maxWidth >= 760.dp

        if (wide) {
            Row(
                modifier = Modifier.fillMaxSize()
            ) {
                if (uiPreferences.railSide == "left") {
                    ZurvanNavigationRail(
                        selected = selected,
                        onSelected = { selected = it }
                    )
                }

                Scaffold(
                containerColor = Color.Transparent,
                    modifier = Modifier.weight(1f),
                    topBar = {
                        TopAppBar(
                            colors = TopAppBarDefaults.topAppBarColors(containerColor = if (liquidGlass) Color.White.copy(alpha = 0.18f) else MaterialTheme.colorScheme.surface),
                            title = {
                                ZurvanSecretTitle()
                            }
                        )
                    }
                ) { padding ->
                    ZurvanDestination(
                        tab = selected,
                        licensed = licensed,
                        trialDaysRemaining = if (entitlement.trialActive) entitlement.daysRemaining else 0,
                        onActivated = { licenseRevision++ },
                        appViewModel = appViewModel,
                        deskViewModel = deskViewModel,
                        modifier = Modifier.padding(padding)
                    )
                }

                if (uiPreferences.railSide == "right") {
                    ZurvanNavigationRail(
                        selected = selected,
                        onSelected = { selected = it }
                    )
                }
            }
        } else {
            Scaffold(
                containerColor = Color.Transparent,
                topBar = {
                    TopAppBar(
                        colors = TopAppBarDefaults.topAppBarColors(containerColor = if (liquidGlass) Color.White.copy(alpha = 0.18f) else MaterialTheme.colorScheme.surface),
                        title = {
                            ZurvanSecretTitle()
                        }
                    )
                },
                bottomBar = {
                    NavigationBar(containerColor = if (ZurvanThemes.active.current.id == "liquid-glass")
                        Color.White.copy(alpha = 0.24f)
                        else MaterialTheme.colorScheme.surface) {
                        ZurvanTab.entries.filter { it.name in ZurvanTabConfig.visible.current }.forEach { tab ->
                            NavigationBarItem(
                                selected = selected == tab,
                                enabled = true,
                                onClick = {
                                    selected = tab
                                },
                                icon = {
                                    Icon(
                                        navigationIcon(tab),
                                        contentDescription =
                                            tab.label
                                    )
                                },
                                label = {
                                    Text(ZurvanLanguages.text(ZurvanLanguages.current.current, tab.name.lowercase()))
                                }
                            )
                        }
                    }
                }
            ) { padding ->
                var horizontalDistance by remember { mutableFloatStateOf(0f) }
                Box(
                    modifier = Modifier
                        .padding(padding)
                        .fillMaxSize()
                        .pointerInput(selected, licensed) {
                            detectHorizontalDragGestures(
                                onDragStart = { horizontalDistance = 0f },
                                onHorizontalDrag = { _, amount -> horizontalDistance += amount },
                                onDragCancel = { horizontalDistance = 0f },
                                onDragEnd = {
                                    if (kotlin.math.abs(horizontalDistance) > 90f) {
                                        val allowed = ZurvanTab.entries.filter {
                                            it.name in visibleTabs &&
                                                true
                                        }
                                        val current = allowed.indexOf(selected).coerceAtLeast(0)
                                        val change = if (horizontalDistance < 0) 1 else -1
                                        selected = allowed[(current + change).coerceIn(0, allowed.lastIndex)]
                                    }
                                    horizontalDistance = 0f
                                }
                            )
                        }
                ) {
                    ZurvanDestination(
                        tab = selected,
                        licensed = licensed,
                        trialDaysRemaining = if (entitlement.trialActive) entitlement.daysRemaining else 0,
                        onActivated = { licenseRevision++ },
                        appViewModel = appViewModel,
                        deskViewModel = deskViewModel,
                        modifier = Modifier.fillMaxSize()
                    )
                }
            }
        }
    }
    }
    }
}

@Composable
private fun ZurvanActivationScreen(modifier: Modifier, onActivated: () -> Unit) {
    val context = LocalContext.current
    var entered by remember { mutableStateOf("") }
    var message by remember { mutableStateOf("کد سخت‌افزاری را برای دریافت لایسنس ارائه دهید.") }
    Column(modifier.fillMaxSize().padding(20.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
        Text("فعال‌سازی زروان", style = MaterialTheme.typography.headlineSmall)
        val hardwareCode = remember { ZurvanActivation.deviceCode(context) }
        Text("کد دستگاه: " + hardwareCode)
        TextButton(onClick = {
            val clipboard = context.getSystemService(Context.CLIPBOARD_SERVICE) as android.content.ClipboardManager
            clipboard.setPrimaryClip(android.content.ClipData.newPlainText("Zurvan device code", hardwareCode))
            message = "کد دستگاه کپی شد."
        }) { Text("کپی کد دستگاه") }
        OutlinedTextField(entered, { entered = it.take(8192) }, label = { Text("کد فعال‌سازی") }, modifier = Modifier.fillMaxWidth())
        Button(onClick = {
            val code = entered.trim()
            if (ZurvanActivation.diagnose(context, code) == ZurvanActivation.Result.VALID) {
                context.getSharedPreferences("zurvan_license", Context.MODE_PRIVATE).edit().putString("activation_code",code).apply()
                message = "فعال‌سازی موفق"
                onActivated()
            } else message = ZurvanActivation.explanation(ZurvanActivation.diagnose(context, code))
        }) { Text("فعال‌سازی") }
        Text(message)
    }
}

@Composable
private fun ZurvanNavigationRail(
    selected: ZurvanTab,
    onSelected: (ZurvanTab) -> Unit
) {
    NavigationRail(
        modifier = Modifier.fillMaxHeight(),
        containerColor = if (ZurvanThemes.active.current.id == "liquid-glass")
            Color.White.copy(alpha = 0.24f) else MaterialTheme.colorScheme.surface
    ) {
        Spacer(Modifier.height(12.dp))

        ZurvanTab.entries.filter { it.name in ZurvanTabConfig.visible.current }.forEach { tab ->
            NavigationRailItem(
                selected = selected == tab,
                onClick = {
                    onSelected(tab)
                },
                icon = {
                    Icon(
                        navigationIcon(tab),
                        contentDescription = tab.label
                    )
                },
                label = {
                    Text(ZurvanLanguages.text(ZurvanLanguages.current.current, tab.name.lowercase()))
                }
            )
        }
    }
}

private fun navigationIcon(
    tab: ZurvanTab
) = when (tab) {
    ZurvanTab.Calendar ->
        Icons.Outlined.CalendarMonth
    ZurvanTab.Desk ->
        Icons.Outlined.Folder
    ZurvanTab.Plans ->
        Icons.Outlined.TaskAlt
    ZurvanTab.Occasions ->
        Icons.Outlined.Event
    ZurvanTab.Reminders ->
        Icons.Outlined.Notifications
    ZurvanTab.Companion ->
        Icons.Outlined.Devices
    ZurvanTab.Settings ->
        Icons.Outlined.Settings
}

@Composable
private fun ZurvanDestination(
    tab: ZurvanTab,
    licensed: Boolean,
    trialDaysRemaining: Int,
    onActivated: () -> Unit,
    appViewModel: ZurvanViewModel,
    deskViewModel: ZurvanDeskViewModel,
    modifier: Modifier
) {
    Column(modifier.fillMaxSize()) {
        if (trialDaysRemaining > 0) {
            Surface(color = MaterialTheme.colorScheme.secondaryContainer) {
                Text("دوره آزمایشی زروان · $trialDaysRemaining روز باقی‌مانده",
                    Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 7.dp),
                    style = MaterialTheme.typography.labelMedium)
            }
        } else if (!licensed) {
            Surface(color = MaterialTheme.colorScheme.tertiaryContainer) {
                Text("دوره آزمایشی پایان یافته · حالت فقط‌خواندنی",
                    Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 7.dp),
                    style = MaterialTheme.typography.labelMedium)
            }
        }
        Box(Modifier.weight(1f).fillMaxWidth()) {
            when (tab) {
                ZurvanTab.Calendar ->
                    if (!licensed) Box(Modifier.fillMaxSize()) {
                        CalendarScreen(viewModel = appViewModel, modifier = Modifier.fillMaxSize())
                        Box(Modifier.fillMaxSize().clickable(enabled = true, onClick = {}).semantics { })
                    } else CalendarScreen(viewModel = appViewModel, modifier = Modifier.fillMaxSize())
                ZurvanTab.Desk ->
                    ZurvanDeskScreen(viewModel = deskViewModel, modifier = Modifier.fillMaxSize())
                ZurvanTab.Plans ->
                    PlansScreen(viewModel = appViewModel, modifier = Modifier.fillMaxSize())
                ZurvanTab.Occasions ->
                    OccasionsScreen(viewModel = appViewModel, modifier = Modifier.fillMaxSize())
                ZurvanTab.Reminders ->
                    RemindersScreen(viewModel = appViewModel, modifier = Modifier.fillMaxSize())
                ZurvanTab.Companion ->
                    CompanionScreen(viewModel = appViewModel, modifier = Modifier.fillMaxSize())
                ZurvanTab.Settings ->
                    SettingsScreen(viewModel = appViewModel, modifier = Modifier.fillMaxSize())
            }
        }
    }
}

@Composable
private fun CalendarScreen(
    viewModel: ZurvanViewModel,
    modifier: Modifier = Modifier
) {
    ZurvanCalendarPanels(viewModel = viewModel, modifier = modifier)
}

@Composable
internal fun CalendarMonthPage(
    viewModel: ZurvanViewModel,
    modifier: Modifier = Modifier,
    scrollMode: Boolean = false
) {
    val plans by viewModel.plans
        .collectAsStateWithLifecycle()

    val reminders by viewModel.reminders
        .collectAsStateWithLifecycle()

    val occasions by viewModel.occasions
        .collectAsStateWithLifecycle()
    val occasionVisibility = ZurvanOccasionDisplay.current(LocalContext.current)

    val notes by viewModel.notes
        .collectAsStateWithLifecycle()

    val mediaTags by viewModel.mediaTags.collectAsStateWithLifecycle()

    val preferences by viewModel
        .uiPreferences
        .collectAsStateWithLifecycle()

    val initial = remember {
        AndroidCalendarEngine
            .currentPersianYearMonth()
    }

    var year by remember {
        mutableIntStateOf(initial.first)
    }

    var month by remember {
        mutableIntStateOf(initial.second)
    }
    val achievementContext = LocalContext.current
    LaunchedEffect(year, month) {
        ZurvanAchievementTracker.record(
            achievementContext, "calendar_month", year = year, month = month
        )
    }
    val updateSeasonArtwork = ZurvanThemes.setDisplayedPersianMonth.current
    LaunchedEffect(month) { updateSeasonArtwork(month) }

    var selectedDay by remember {
        mutableStateOf<CalendarDayCell?>(null)
    }

    var addPlanDate by remember {
        mutableStateOf<String?>(null)
    }

    var addReminderDate by remember {
        mutableStateOf<String?>(null)
    }

    var showJumpDialog by remember {
        mutableStateOf(false)
    }

    var showConverterDialog by remember {
        mutableStateOf(false)
    }

    var pendingSelectedDay by remember {
        mutableIntStateOf(0)
    }

    val model = remember(
        year,
        month
    ) {
        AndroidCalendarEngine
            .buildPersianMonth(
                year,
                month
            )
    }

    Column(
        modifier = modifier
            .fillMaxSize()
            .padding(12.dp),
        verticalArrangement =
            Arrangement.spacedBy(8.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment =
                Alignment.CenterVertically,
            horizontalArrangement =
                Arrangement.SpaceBetween
        ) {
            IconButton(
                onClick = {
                    val shifted =
                        AndroidCalendarEngine
                            .shiftMonth(
                                year,
                                month,
                                -1
                            )
                    year = shifted.first
                    month = shifted.second
                }
            ) {
                Icon(
                    Icons.Outlined.ChevronRight,
                    contentDescription =
                        "ماه قبل"
                )
            }

            Column(
                horizontalAlignment =
                    Alignment.CenterHorizontally
            ) {
                var monthsMenu by remember { mutableStateOf(false) }
                var yearsMenu by remember { mutableStateOf(false) }
                val monthSymbols = listOf("🌷","🌱","☀️","🌞","🌻","🌾","🍂","🍁","🌧️","❄️","☃️","🌸")
                val monthNames = listOf("فروردین","اردیبهشت","خرداد","تیر","مرداد","شهریور","مهر","آبان","آذر","دی","بهمن","اسفند")
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Box {
                        TextButton(onClick = { monthsMenu = true }) {
                            Text(monthSymbols[month - 1] + " " + model.monthName + " ▾",
                                fontWeight = FontWeight.Bold)
                        }
                        DropdownMenu(expanded = monthsMenu, onDismissRequest = { monthsMenu = false }) {
                            monthNames.forEachIndexed { index, name ->
                                DropdownMenuItem(
                                    text = { Text(monthSymbols[index] + " " + name) },
                                    onClick = {
                                        // Dismiss the popup before rebuilding the month grid.
                                        // Otherwise the popup can hold references to disposed day cells.
                                        monthsMenu = false
                                        val selectedMonth = (index + 1).coerceIn(1, 12)
                                        if (selectedMonth != month) {
                                            selectedDay = null
                                            pendingSelectedDay = 0
                                            month = selectedMonth
                                        }
                                    }
                                )
                            }
                        }
                    }
                    Box {
                        TextButton(onClick = { yearsMenu = true }) {
                            Text(toPersianDigits(year.toString()) + " ▾", fontWeight = FontWeight.Bold)
                        }
                        DropdownMenu(expanded = yearsMenu, onDismissRequest = { yearsMenu = false }) {
                            ((year - 20)..(year + 20)).forEach { value ->
                                DropdownMenuItem(
                                    text = { Text(toPersianDigits(value.toString())) },
                                    onClick = { year = value; yearsMenu = false }
                                )
                            }
                        }
                    }
                }

                Text(
                    text =
                        preferences
                            .calendarOrder
                            .filterIndexed { index, _ ->
                                index == 0 || (index == 1 && preferences.showSecondaryCalendar) ||
                                    (index == 2 && preferences.showTertiaryCalendar)
                            }
                            .joinToString(
                                " · "
                            ) {
                                it.label
                            },
                    style =
                        MaterialTheme
                            .typography
                            .labelMedium
                )
                if (occasionVisibility.pahlavi) {
                    Text(
                        "سال شاهنشاهی: " + toPersianDigits((year + 1180).toString()),
                        style = MaterialTheme.typography.labelSmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            }

            IconButton(
                onClick = {
                    val shifted =
                        AndroidCalendarEngine
                            .shiftMonth(
                                year,
                                month,
                                1
                            )
                    year = shifted.first
                    month = shifted.second
                }
            ) {
                Icon(
                    Icons.Outlined.ChevronLeft,
                    contentDescription =
                        "ماه بعد"
                )
            }
        }

        Row(
            modifier =
                Modifier.fillMaxWidth(),
            horizontalArrangement =
                Arrangement.Center
        ) {
            TextButton(
                onClick = {
                    showJumpDialog = true
                }
            ) {
                Icon(
                    Icons.Outlined.NearMe,
                    contentDescription = null
                )
                Spacer(
                    Modifier.width(4.dp)
                )
                Text("پرش به تاریخ")
            }

            TextButton(
                onClick = {
                    showConverterDialog = true
                }
            ) {
                Icon(
                    Icons.Outlined.SwapHoriz,
                    contentDescription = null
                )
                Spacer(
                    Modifier.width(4.dp)
                )
                Text("مبدل تاریخ")
            }
        }

        // Same controls are available on the calendar itself, not only Settings.
        var calendarDisplayMenu by remember { mutableStateOf(false) }
        Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
            TextButton(onClick = { calendarDisplayMenu = true }) {
                Icon(Icons.Outlined.Tune, contentDescription = null)
                Spacer(Modifier.width(4.dp))
                Text("نمایش تقویم‌ها")
            }
            DropdownMenu(
                expanded = calendarDisplayMenu,
                onDismissRequest = { calendarDisplayMenu = false }
            ) {
                CalendarPriority.entries.forEach { calendar ->
                    DropdownMenuItem(
                        text = {
                            Text((if (preferences.calendarOrder.firstOrNull() == calendar)
                                "✓ " else "") + "تقویم اصلی: " + calendar.label)
                        },
                        onClick = {
                            val order = preferences.calendarOrder.toMutableList()
                            order.remove(calendar)
                            order.add(0, calendar)
                            viewModel.setCalendarOrder(order)
                            calendarDisplayMenu = false
                        }
                    )
                }
                DropdownMenuItem(
                    text = { Text((if (preferences.showSecondaryCalendar) "☑ " else "□ ") + "تقویم دوم") },
                    onClick = {
                        viewModel.setCalendarVisibility(1, !preferences.showSecondaryCalendar)
                        calendarDisplayMenu = false
                    }
                )
                DropdownMenuItem(
                    text = { Text((if (preferences.showTertiaryCalendar) "☑ " else "□ ") + "تقویم سوم") },
                    onClick = {
                        viewModel.setCalendarVisibility(2, !preferences.showTertiaryCalendar)
                        calendarDisplayMenu = false
                    }
                )
            }
        }

        val weekRightToLeft = ZurvanThemes.weekRightToLeft.current
        CompositionLocalProvider(LocalLayoutDirection provides
            if (weekRightToLeft) LayoutDirection.Rtl else LayoutDirection.Ltr) {
        WeekdayHeader()

        LazyVerticalGrid(
            columns = GridCells.Fixed(7),
            modifier = if (scrollMode) Modifier
                .fillMaxWidth()
                .height(((model.days.size + model.leadingBlankCount + 6) / 7 * 86).dp)
            else Modifier
                .weight(1f)
                .fillMaxWidth(),
            contentPadding =
                PaddingValues(2.dp),
            horizontalArrangement =
                Arrangement.spacedBy(4.dp),
            verticalArrangement =
                Arrangement.spacedBy(4.dp),
            userScrollEnabled = false
        ) {
            items(
                count =
                    model.leadingBlankCount
            ) {
                Spacer(
                    modifier =
                        Modifier.height(82.dp)
                )
            }

            gridItems(
                model.days,
                key = {
                    it.persianKey
                }
            ) { day ->
                val dayOccasions = ZurvanBuiltInOccasions.onDay(day, occasions, occasionVisibility)
                val dayHasContent =
                    plans.any {
                        it.dateKey ==
                            day.persianKey
                    } ||
                    reminders.any {
                        it.dateKey ==
                            day.persianKey
                    } ||
                    notes.any {
                        it.dateKey ==
                            day.persianKey
                    } ||
                    dayOccasions.isNotEmpty()
                CalendarDayCard(
                    day = day,
                    isHoliday = ZurvanDayFlags.isHoliday(day, occasions),
                    isMourning = ZurvanDayFlags.isMourning(day, dayOccasions),
                    occasionIcons = dayOccasions.map { ZurvanBuiltInOccasions.iconFor(it.title) }.distinct(),
                    hasOccasion = dayOccasions.isNotEmpty(),
                    isCelebration = dayOccasions.any {
                        listOf("عید", "میلاد", "جشن", "ولادت").any { key -> it.title.contains(key) } },
                    calendarOrder =
                        preferences
                            .calendarOrder,
                    showSecondaryCalendar = preferences.showSecondaryCalendar,
                    showTertiaryCalendar = preferences.showTertiaryCalendar,
                    cornerRadius =
                        preferences
                            .cornerRadius,
                    planIcons = plans.filter { it.dateKey == day.persianKey }.map { it.icon },
                    hasContent =
                        dayHasContent,
                    hasNote = notes.any { it.dateKey == day.persianKey },
                    hasMedia = preferences.dayMediaEnabled && mediaTags.any { it.dateKey == day.persianKey },
                    onClick = {
                        selectedDay = day
                    }
                )
            }
        }
        }
        val gregorianMonthNames = listOf(
            "ژانویه", "فوریه", "مارس", "آوریل", "مه", "ژوئن",
            "ژوئیه", "اوت", "سپتامبر", "اکتبر", "نوامبر", "دسامبر"
        )
        val hijriMonthNames = listOf(
            "محرم", "صفر", "ربیع‌الاول", "ربیع‌الثانی", "جمادی‌الاول",
            "جمادی‌الثانی", "رجب", "شعبان", "رمضان", "شوال",
            "ذی‌القعده", "ذی‌الحجه"
        )
        val gregorianMonthsInRange = model.days
            .map { it.gregorianMonth }
            .distinct()
            .mapNotNull { gregorianMonthNames.getOrNull(it - 1) }
        val hijriMonthsInRange = model.days
            .map { it.hijriMonth }
            .distinct()
            .mapNotNull { hijriMonthNames.getOrNull(it - 1) }
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 8.dp, vertical = 2.dp),
            horizontalArrangement = Arrangement.SpaceEvenly,
            verticalAlignment = Alignment.CenterVertically
        ) {
            if (preferences.calendarOrder.indexOf(CalendarPriority.GREGORIAN).let {
                    it == 0 || (it == 1 && preferences.showSecondaryCalendar) ||
                        (it == 2 && preferences.showTertiaryCalendar)
                }) Text(
                "میلادی: " + gregorianMonthsInRange.joinToString(" / "),
                style = MaterialTheme.typography.labelMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
            if (preferences.calendarOrder.indexOf(CalendarPriority.HIJRI).let {
                    it == 0 || (it == 1 && preferences.showSecondaryCalendar) ||
                        (it == 2 && preferences.showTertiaryCalendar)
                }) Text(
                "قمری: " + hijriMonthsInRange.joinToString(" / "),
                style = MaterialTheme.typography.labelMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }
    }

    LaunchedEffect(
        year,
        month,
        pendingSelectedDay
    ) {
        if (pendingSelectedDay > 0) {
            selectedDay =
                model.days.firstOrNull {
                    it.persianDay ==
                        pendingSelectedDay
                }
            pendingSelectedDay = 0
        }
    }

    selectedDay?.let { day ->
        DayDetailsSheet(
            day = day,
            plans = plans.filter {
                it.dateKey ==
                    day.persianKey
            },
            reminders =
                reminders.filter {
                    it.dateKey ==
                        day.persianKey
                },
            occasions = ZurvanBuiltInOccasions.onDay(day, occasions, occasionVisibility),
            note = notes.firstOrNull {
                it.dateKey ==
                    day.persianKey
            },
            dayMediaEnabled = preferences.dayMediaEnabled,
            mediaTags = mediaTags.filter { it.dateKey == day.persianKey },
            onAddMedia = { uri, name, mime, tags -> viewModel.addMediaTag(day.persianKey, uri, name, mime, tags) },
            onUpdateMediaTags = viewModel::updateMediaTags,
            onDeleteMedia = viewModel::deleteMediaTag,
            onDismiss = {
                selectedDay = null
            },
            onSaveNote = {
                    text,
                    isPrivate ->
                viewModel.saveNote(
                    day.persianKey,
                    text,
                    isPrivate
                )
            },
            onAddPlan = {
                addPlanDate =
                    day.persianKey
            },
            onAddReminder = {
                addReminderDate =
                    day.persianKey
            },
            onTogglePlan = { viewModel.togglePlan(it) },
            onDeletePlan = { viewModel.deletePlan(it) },
            onAcknowledgeReminder = {
                viewModel
                    .acknowledgeReminder(it)
            }
        )
    }

    addPlanDate?.let { dateKey ->
        PlanDialog(
            initialDateKey = dateKey,
            onDismiss = {
                addPlanDate = null
            },
            onSave = {
                    title,
                    finalDateKey,
                    hour,
                    minute,
                    kind,
                    isPrivate,
                    icon,
                    deleteAfterDays ->
                viewModel.addPlan(
                    title,
                    finalDateKey,
                    hour,
                    minute,
                    kind,
                    isPrivate,
                    icon,
                    deleteAfterDays
                )
                addPlanDate = null
            }
        )
    }

    addReminderDate?.let { dateKey ->
        ReminderDialog(
            initialDateKey = dateKey,
            onDismiss = {
                addReminderDate = null
            },
            onSave = {
                    title,
                    finalDateKey,
                    hour,
                    minute,
                    isPrivate,
                    repeatCount,
                    repeatInterval ->
                viewModel.addReminder(
                    title,
                    finalDateKey,
                    hour,
                    minute,
                    isPrivate,
                    repeatCount,
                    repeatInterval
                )
                addReminderDate = null
            }
        )
    }

    if (showJumpDialog) {
        JumpToDateDialog(
            onDismiss = {
                showJumpDialog = false
            },
            onJump = { result ->
                year = result.persianYear
                month = result.persianMonth
                pendingSelectedDay =
                    result.persianDay
                showJumpDialog = false
            }
        )
    }

    if (showConverterDialog) {
        DateConverterDialog(
            onDismiss = {
                showConverterDialog = false
            }
        )
    }
}

@Composable
private fun WeekdayHeader() {
    val names = listOf("شنبه", "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه")
    Row(modifier = Modifier.fillMaxWidth()) {
        names.forEachIndexed { index, value ->
            Text(
                text = value,
                modifier = Modifier.weight(1f),
                fontSize = 9.sp,
                maxLines = 2,
                softWrap = true,
                lineHeight = 11.sp,
                textAlign = TextAlign.Center,
                fontWeight = FontWeight.SemiBold,
                color = if (index == 6) MaterialTheme.colorScheme.error
                        else MaterialTheme.colorScheme.onSurface
            )
        }
    }
}

@Composable
private fun CalendarDayCard(
    day: CalendarDayCell,
    isHoliday: Boolean,
    isMourning: Boolean,
    occasionIcons: List<String>,
    hasOccasion: Boolean,
    isCelebration: Boolean,
    calendarOrder:
        List<CalendarPriority>,
    showSecondaryCalendar: Boolean,
    showTertiaryCalendar: Boolean,
    cornerRadius: Float,
    hasContent: Boolean,
    hasNote: Boolean,
    hasMedia: Boolean,
    planIcons: List<String>,
    onClick: () -> Unit
) {
    val weekdayColors = ZurvanThemes.weekdayColors.current
    val order = if (
        calendarOrder.size == 3
    ) {
        calendarOrder
    } else {
        AndroidUiPreferences()
            .calendarOrder
    }

    val primary =
        calendarDayValue(
            day,
            order[0]
        )

    val secondary =
        calendarDayValue(
            day,
            order[1]
        )

    val tertiary =
        calendarDayValue(
            day,
            order[2]
        )

    val isGlassDay = ZurvanThemes.active.current.id == "liquid-glass"
    Card(
        modifier = Modifier
            .fillMaxWidth()
            .height(82.dp)
            .clickable(
                onClick = onClick
            ),
        shape =
            RoundedCornerShape(
                cornerRadius.dp
            ),
        border = if (isGlassDay) BorderStroke(0.8.dp, Color.White.copy(alpha = 0.65f)) else null,
        colors =
            CardDefaults.cardColors(
                containerColor =
                    if (isGlassDay) {
                        if (day.isToday) Color(0x775B9FE6) else Color.White.copy(alpha = 0.19f)
                    } else if (day.isToday) {
                        MaterialTheme.colorScheme.primaryContainer
                    } else if (day.weekColumn in 0..6 && weekdayColors.size == 7) {
                        weekdayColors[day.weekColumn]
                    } else {
                        MaterialTheme
                            .colorScheme
                            .surfaceVariant
                    }
            )
    ) {
        Box(
            modifier = Modifier
                .fillMaxSize()
                .padding(6.dp)
        ) {
            Text(
                text = primary,
                modifier =
                    Modifier.align(
                        Alignment.Center
                    ),
                style =
                    MaterialTheme
                        .typography
                        .titleMedium,
                fontWeight =
                    FontWeight.Bold,
                color = if (
                    isHoliday
                ) {
                    MaterialTheme
                        .colorScheme
                        .error
                } else {
                    MaterialTheme
                        .colorScheme
                        .onSurface
                }
            )

            if (showSecondaryCalendar) Text(
                text = secondary,
                modifier =
                    Modifier.align(
                        Alignment.TopEnd
                    ),
                style =
                    MaterialTheme
                        .typography
                        .labelSmall
            )

            if (showTertiaryCalendar) Text(
                text = tertiary,
                modifier =
                    Modifier.align(
                        Alignment.BottomStart
                    ),
                style =
                    MaterialTheme
                        .typography
                        .labelSmall
            )

            if (occasionIcons.isNotEmpty()) {
                Row(
                    modifier = Modifier.align(Alignment.TopStart),
                    horizontalArrangement = Arrangement.spacedBy(2.dp)
                ) {
                    occasionIcons.take(2).forEach { emoji ->
                        Text(emoji, style = MaterialTheme.typography.labelMedium)
                    }
                    if (occasionIcons.size > 2) {
                        Text("+", style = MaterialTheme.typography.labelSmall)
                    }
                }
            }

            if (isHoliday && !day.isFriday) {
                Box(Modifier.align(Alignment.TopEnd).size(6.dp)
                    .background(Color.Red, RoundedCornerShape(100)))
            }

            if (hasMedia) {
                Icon(
                    Icons.Outlined.Collections,
                    contentDescription = "رسانه پیوندخورده",
                    modifier = Modifier.align(Alignment.BottomEnd).size(13.dp),
                    tint = MaterialTheme.colorScheme.primary
                )
            }

            if (planIcons.isNotEmpty()) {
                Row(
                    modifier = Modifier.align(Alignment.BottomCenter),
                    horizontalArrangement = Arrangement.spacedBy(1.dp)
                ) {
                    planIcons.distinct().take(2).forEach { symbol ->
                        Text(symbol, style = MaterialTheme.typography.labelSmall)
                    }
                    if (planIcons.distinct().size > 2) {
                        Text("+", style = MaterialTheme.typography.labelSmall)
                    }
                }
            }
            if (hasNote) {
                Text("📝", modifier = Modifier.align(Alignment.BottomEnd),
                    style = MaterialTheme.typography.labelMedium)
            } else if (hasContent) {
                Box(
                    modifier =
                        Modifier
                            .size(7.dp)
                            .align(
                                Alignment.BottomEnd
                            )
                ) {
                    Surface(
                        modifier =
                            Modifier.fillMaxSize(),
                        shape =
                            RoundedCornerShape(
                                100
                            ),
                        color =
                            MaterialTheme
                                .colorScheme
                                .primary
                    ) {}
                }
            }
        }
    }
}

private fun calendarDayValue(
    day: CalendarDayCell,
    priority: CalendarPriority
): String = when (priority) {
    CalendarPriority.PERSIAN ->
        toPersianDigits(
            day.persianDay.toString()
        )

    CalendarPriority.HIJRI ->
        toArabicDigits(
            day.hijriDay.toString()
        )

    CalendarPriority.GREGORIAN ->
        day.gregorianDay.toString()
}

private fun occasionMatches(
    day: CalendarDayCell,
    occasion: LocalOccasion
): Boolean = when (
    occasion.calendar
) {
    CalendarPriority.PERSIAN ->
        occasion.month ==
            day.persianMonth &&
            occasion.day ==
                day.persianDay

    CalendarPriority.HIJRI ->
        occasion.month ==
            day.hijriMonth &&
            occasion.day ==
                day.hijriDay

    CalendarPriority.GREGORIAN ->
        occasion.month ==
            day.gregorianMonth &&
            occasion.day ==
                day.gregorianDay
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun DayDetailsSheet(
    day: CalendarDayCell,
    plans: List<LocalPlan>,
    reminders: List<LocalReminder>,
    occasions: List<LocalOccasion>,
    note: LocalDayNote?,
    dayMediaEnabled: Boolean,
    mediaTags: List<LocalMediaTag>,
    onAddMedia: (String, String, String, List<String>) -> Unit,
    onUpdateMediaTags: (String, List<String>) -> Unit,
    onDeleteMedia: (String) -> Unit,
    onDismiss: () -> Unit,
    onSaveNote: (
        String,
        Boolean
    ) -> Unit,
    onAddPlan: () -> Unit,
    onAddReminder: () -> Unit,
    onTogglePlan: (String) -> Unit,
    onDeletePlan: (String) -> Unit,
    onAcknowledgeReminder:
        (String) -> Unit
) {
    var noteText by remember(
        note?.text,
        day.persianKey
    ) {
        mutableStateOf(
            note?.text.orEmpty()
        )
    }

    var privateNote by remember(
        note?.isPrivate,
        day.persianKey
    ) {
        mutableStateOf(
            note?.isPrivate == true
        )
    }

    ModalBottomSheet(
        onDismissRequest =
            onDismiss
    ) {
        LazyColumn(
            modifier = Modifier
                .fillMaxWidth()
                .padding(
                    horizontal = 16.dp
                ),
            verticalArrangement =
                Arrangement.spacedBy(
                    10.dp
                ),
            contentPadding =
                PaddingValues(
                    bottom = 28.dp
                )
        ) {
            item {
                Text(
                    text =
                        toPersianDigits(
                            day.persianYear
                                .toString()
                        ) +
                            "/" +
                            toPersianDigits(
                                day.persianMonth
                                    .toString()
                            ) +
                            "/" +
                            toPersianDigits(
                                day.persianDay
                                    .toString()
                            ),
                    style =
                        MaterialTheme
                            .typography
                            .headlineSmall
                )
            }

            item {
                Text(
                    text =
                        "میلادی: " +
                            day.gregorianYear +
                            "/" +
                            day.gregorianMonth +
                            "/" +
                            day.gregorianDay +
                            " · قمری: " +
                            toArabicDigits(
                                day.hijriYear
                                    .toString()
                            ) +
                            "/" +
                            toArabicDigits(
                                day.hijriMonth
                                    .toString()
                            ) +
                            "/" +
                            toArabicDigits(
                                day.hijriDay
                                    .toString()
                            )
                )
            }

            item {
                SectionTitle("یادداشت")
            }

            item {
                OutlinedTextField(
                    value = noteText,
                    onValueChange = {
                        noteText = it
                    },
                    modifier =
                        Modifier.fillMaxWidth(),
                    minLines = 3,
                    label = {
                        Text(
                            "یادداشت روز"
                        )
                    }
                )
            }

            item {
                Row(
                    verticalAlignment =
                        Alignment.CenterVertically
                ) {
                    Checkbox(
                        checked =
                            privateNote,
                        onCheckedChange = {
                            privateNote =
                                it
                        }
                    )
                    Text(
                        "یادداشت خصوصی"
                    )
                }
            }

            if (note != null) {
                item {
                    TextButton(onClick = {
                        onSaveNote("", privateNote)
                        onDismiss()
                    }) { Text("حذف یادداشت", color = MaterialTheme.colorScheme.error) }
                }
            }
            item {
                Button(
                    onClick = {
                        onSaveNote(
                            noteText,
                            privateNote
                        )
                        onDismiss()
                    },
                    modifier =
                        Modifier.fillMaxWidth()
                ) {
                    Text(
                        "ذخیره یادداشت"
                    )
                }
            }

            item {
                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            8.dp
                        )
                ) {
                    Button(
                        onClick = onAddPlan
                    ) {
                        Text(
                            "رویداد/کار"
                        )
                    }

                    Button(
                        onClick =
                            onAddReminder
                    ) {
                        Text("یادآور")
                    }
                }
            }

            if (dayMediaEnabled) {
                item(key = "day_media_" + day.persianKey) {
                    DayMediaSection(
                        dateKey = day.persianKey,
                        mediaTags = mediaTags,
                        onAdd = onAddMedia,
                        onUpdateTags = onUpdateMediaTags,
                        onDelete = onDeleteMedia
                    )
                }
            }

            item {
                SectionTitle("مناسبت‌های این روز")
            }

            if (occasions.isEmpty()) {
                item {
                    Text(
                        "برای این تاریخ مناسبتی در اطلاعات برنامه ثبت نشده است.",
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        style = MaterialTheme.typography.bodyMedium,
                        modifier = Modifier.fillMaxWidth().padding(vertical = 8.dp)
                    )
                }
            } else {
                items(occasions, key = { "occasion-" + it.id }) { occasion ->
                    val title = occasion.title
                    val isMourning = listOf("شهادت", "رحلت", "وفات", "عزاداری", "سوگواری", "عاشورا", "تاسوعا", "اربعین")
                        .any { title.contains(it) }
                    val isHoliday = title.contains("تعطیل")
                    val isCelebration = listOf("عید", "میلاد", "ولادت", "جشن")
                        .any { title.contains(it) }
                    val symbol = when {
                        isMourning -> "🎗"
                        isCelebration -> "🎉"
                        isHoliday -> "🔴"
                        title.contains("دیابت") -> "🔵"
                        title.contains("صلح") -> "🕊️"
                        title.contains("علم") -> "🎓"
                        else -> "📅"
                    }
                    Card(
                        modifier = Modifier.fillMaxWidth(),
                        shape = RoundedCornerShape(16.dp),
                        colors = CardDefaults.cardColors(
                            containerColor = MaterialTheme.colorScheme.surfaceVariant.copy(alpha = 0.55f)
                        )
                    ) {
                        Row(
                            modifier = Modifier.fillMaxWidth().padding(14.dp),
                            verticalAlignment = Alignment.CenterVertically,
                            horizontalArrangement = Arrangement.spacedBy(12.dp)
                        ) {
                            Text(symbol, style = MaterialTheme.typography.titleLarge)
                            Column(modifier = Modifier.weight(1f)) {
                                Text(
                                    title,
                                    style = MaterialTheme.typography.titleSmall,
                                    fontWeight = FontWeight.SemiBold,
                                    color = if (isHoliday) MaterialTheme.colorScheme.error
                                            else MaterialTheme.colorScheme.onSurface
                                )
                                Text(
                                    occasion.calendar.label,
                                    style = MaterialTheme.typography.labelSmall,
                                    color = MaterialTheme.colorScheme.onSurfaceVariant
                                )
                            }
                        }
                    }
                }
            }

            if (plans.isNotEmpty()) {
                item {
                    SectionTitle(
                        "برنامه‌ها"
                    )
                }

                items(
                    plans,
                    key = { it.id }
                ) { item ->
                    ListItem(
                        headlineContent = {
                            Text(
                                if (
                                    item.isPrivate
                                ) {
                                    "رویداد خصوصی"
                                } else {
                                    item.title
                                }
                            )
                        },
                        supportingContent = {
                            Text(
                                formatTime(
                                    item.hour,
                                    item.minute
                                )
                            )
                        },
                        trailingContent = {
                            IconButton(onClick = { onDeletePlan(item.id) }) {
                                Icon(Icons.Outlined.Delete, contentDescription = "حذف رویداد")
                            }
                        },
                        leadingContent = {
                            Checkbox(
                                checked =
                                    item.completed,
                                onCheckedChange = {
                                    onTogglePlan(
                                        item.id
                                    )
                                }
                            )
                        }
                    )
                }
            }

            if (reminders.isNotEmpty()) {
                item {
                    SectionTitle(
                        "یادآورها"
                    )
                }

                items(
                    reminders,
                    key = { it.id }
                ) { item ->
                    ListItem(
                        headlineContent = {
                            Text(
                                if (
                                    item.isPrivate
                                ) {
                                    "یادآور خصوصی"
                                } else {
                                    item.title
                                }
                            )
                        },
                        supportingContent = {
                            Text(
                                formatTime(
                                    item.hour,
                                    item.minute
                                ) +
                                    " · " +
                                    item.repeatCount +
                                    " هشدار"
                            )
                        },
                        trailingContent = {
                            if (
                                !item.acknowledged
                            ) {
                                TextButton(
                                    onClick = {
                                        onAcknowledgeReminder(
                                            item.id
                                        )
                                    }
                                ) {
                                    Text(
                                        "متوجه شدم"
                                    )
                                }
                            }
                        }
                    )
                }
            }


        }
    }
}

@Composable
private fun PlansScreen(
    viewModel: ZurvanViewModel,
    modifier: Modifier = Modifier
) {
    // New plan workspace: personal and team remain separate.
    // Legacy planning data is preserved in storage but its old screens are not shown.
    ZurvanPersonalKanban(modifier)
}

@Composable
private fun OccasionsScreen(
    viewModel: ZurvanViewModel,
    modifier: Modifier = Modifier
) {
    val context = LocalContext.current
    val occasions by viewModel.occasions.collectAsStateWithLifecycle()
    val occasionVisibility = ZurvanOccasionDisplay.current(context)
    val currentYear = remember { AndroidCalendarEngine.currentPersianYearMonth().first }
    var officialItems by remember(currentYear) { mutableStateOf(ZurvanOccasionDatabase.officialTimeline(context, currentYear)) }
    var updating by remember { mutableStateOf(false) }
    var showDialog by remember { mutableStateOf(false) }
    val monthNames = remember { listOf("فروردین","اردیبهشت","خرداد","تیر","مرداد","شهریور","مهر","آبان","آذر","دی","بهمن","اسفند") }
    val visibleTimeline = remember(officialItems, occasionVisibility, currentYear) {
        val official = officialItems.filter(occasionVisibility::includesOfficial)
        val other = if (!occasionVisibility.enabled) emptyList() else
            (1..12).flatMap { month ->
                AndroidCalendarEngine.buildPersianMonth(currentYear, month).days.flatMap { day ->
                    ZurvanBuiltInOccasions.onDay(day, emptyList(), occasionVisibility)
                        .filter { it.sourceCategory in setOf("gregorian", "pahlavi") }
                        .map { item ->
                            OfficialAnnualOccasion(item.id + "-" + currentYear, currentYear,
                                day.persianMonth, day.persianDay, item.title,
                                isHoliday = false, categories = listOf(item.sourceCategory))
                        }
                }
            }
        (official + other).distinctBy { "${it.month}/${it.day}/${it.title}" }
    }
    val groupedItems = visibleTimeline.groupBy { it.month }.toSortedMap()
    val personalOccasions = remember(occasions) {
        occasions.sortedWith(compareBy<LocalOccasion> { it.calendar.ordinal }.thenBy { it.month }.thenBy { it.day })
    }
    // Read the saved style for the banner; style selection is located in Settings > Appearance.
    val zodiacStyles = listOf(
        Triple("cosmic", "کیهانی کلاسیک", "✦"),
        Triple("neon", "فانتزی نورانی", "☄"),
        Triple("minimal", "مینیمال مدرن", "☾"),
        Triple("watercolor", "آبرنگی هنری", "✿"),
        Triple("mythic", "اسطوره‌ای", "♜"),
        Triple("cute_1", "کیوت ۱", "☺"),
        Triple("cute_2", "کیوت ۲", "♡"),
        Triple("cute_3", "کیوت ۳", "✿"),
        Triple("luxury", "سه‌بعدی لوکس", "✧")
    )
    val zodiacPrefs = remember(context) { context.getSharedPreferences("zurvan_zodiac", Context.MODE_PRIVATE) }
    var selectedZodiacStyle by remember { mutableStateOf(zodiacPrefs.getString("style", "cosmic")?.let { if (it == "cute") "cute_1" else it } ?: "cosmic") }
    LaunchedEffect(currentYear) {
        if (officialItems.isEmpty()) updating = true
    }
    LaunchedEffect(currentYear, updating) {
        if (updating) {
            withContext(Dispatchers.IO) { runCatching { ZurvanOccasionDatabase.update(context, currentYear) } }
            ZurvanBuiltInOccasions.reload(context)
            officialItems = ZurvanOccasionDatabase.officialTimeline(context, currentYear)
            updating = false
        }
    }

    LazyColumn(
        modifier = modifier.fillMaxSize(),
        contentPadding = PaddingValues(12.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp)
    ) {
        item(key = "occasions_header") {
            ScreenHeader(title = "مناسبت‌ها", actionText = "افزودن", onAction = { showDialog = true })
        }
        item(key = "zodiac_art_header") {
            val styleIndex = zodiacStyles.indexOfFirst { it.first == selectedZodiacStyle }.coerceAtLeast(0)
            val bannerColors = when (selectedZodiacStyle) {
                "neon" -> listOf(Color(0xFF190B42), Color(0xFF6525A8))
                "minimal" -> listOf(Color(0xFF171A24), Color(0xFF414655))
                "watercolor" -> listOf(Color(0xFF60436E), Color(0xFFB879A0))
                "mythic" -> listOf(Color(0xFF38200D), Color(0xFF93602C))
                "cute", "cute_1", "cute_2", "cute_3" -> listOf(Color(0xFF6D3157), Color(0xFFC879A8))
                "luxury" -> listOf(Color(0xFF102536), Color(0xFF53647E))
                else -> listOf(Color(0xFF100D35), Color(0xFF39236F))
            }
            Card(
                modifier = Modifier.fillMaxWidth(),
                colors = CardDefaults.cardColors(containerColor = bannerColors.first()),
                shape = RoundedCornerShape(18.dp)
            ) {
                Row(
                    Modifier.fillMaxWidth().background(androidx.compose.ui.graphics.Brush.linearGradient(bannerColors)).padding(16.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(Modifier.weight(1f)) {
                        Text("مناسبت‌ها", style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold, color = Color.White)
                        Text("تقویم رسمی و رویدادهای سال", style = MaterialTheme.typography.bodySmall, color = Color.White.copy(alpha = .82f))
                        Text("نمادهای فلکی و حال‌وهوای کیهانی زروان", style = MaterialTheme.typography.labelSmall, color = Color.White.copy(alpha = .78f))
                    }
                    ZodiacArtworkImage(
                        month = AndroidCalendarEngine.currentPersianYearMonth().second,
                        styleId = selectedZodiacStyle,
                        modifier = Modifier.size(92.dp)
                    )
                }
            }
        }
        item(key = "official_timeline_header") {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text("تقویم رسمی سال ${currentYear}", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                    Text("${visibleTimeline.size} مناسبت در تایملاین سالانه", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                IconButton(enabled = !updating, onClick = { updating = true }) {
                    Icon(Icons.Outlined.Refresh, contentDescription = "به‌روزرسانی مناسبت‌ها")
                }
            }
            if (updating) LinearProgressIndicator(Modifier.fillMaxWidth())
        }
        if (visibleTimeline.isEmpty()) {
            item(key = "official_timeline_empty") {
                Text("تقویم رسمی این سال هنوز دریافت نشده است.", color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodySmall)
            }
        } else {
            groupedItems.forEach { (month, entries) ->
                item(key = "month_${month}") {
                    Box(Modifier.fillMaxWidth().padding(vertical = 4.dp)) {
                        // The zodiac artwork is twice its former size and is
                        // deliberately layered beneath the month/event text.
                        ZodiacArtworkImage(
                            month = month,
                            styleId = selectedZodiacStyle,
                            modifier = Modifier.align(Alignment.TopEnd).size(144.dp).alpha(0.5f)
                        )
                        Column(Modifier.fillMaxWidth()) {
                            Row(
                                Modifier.fillMaxWidth().padding(top = 6.dp, bottom = 6.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Surface(color = MaterialTheme.colorScheme.primaryContainer, shape = RoundedCornerShape(10.dp)) {
                                    Text(monthNames[month - 1], modifier = Modifier.padding(horizontal = 10.dp, vertical = 5.dp), color = MaterialTheme.colorScheme.onPrimaryContainer, fontWeight = FontWeight.SemiBold)
                                }
                                Spacer(Modifier.weight(1f))
                                Text("${entries.size} رویداد", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            entries.forEach { item ->
                                val holidayColor = if (item.isHoliday) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface
                                Row(
                                    Modifier.fillMaxWidth().padding(start = 4.dp, top = 2.dp, bottom = 2.dp),
                                    verticalAlignment = Alignment.CenterVertically
                                ) {
                                    Text(
                                        toPersianDigits(item.day.toString()),
                                        modifier = Modifier.width(42.dp),
                                        style = MaterialTheme.typography.titleMedium,
                                        fontWeight = FontWeight.Bold,
                                        textAlign = TextAlign.Center,
                                        color = holidayColor
                                    )
                                    Box(
                                        Modifier.width(2.dp).height(34.dp)
                                            .background(if (item.isHoliday) holidayColor else MaterialTheme.colorScheme.outlineVariant)
                                    )
                                    Column(Modifier.weight(1f).padding(start = 10.dp, top = 4.dp, bottom = 4.dp)) {
                                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(5.dp)) {
                                            Text(ZurvanBuiltInOccasions.iconFor(item.title), style = MaterialTheme.typography.bodyMedium)
                                            Text(
                                                item.title,
                                                style = MaterialTheme.typography.bodyMedium,
                                                fontWeight = if (item.isHoliday) FontWeight.Bold else FontWeight.Normal,
                                                color = holidayColor
                                            )
                                        }
                                        Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                                            Text(
                                                "${toPersianDigits(item.day.toString())} ${monthNames[month - 1]}",
                                                style = MaterialTheme.typography.labelSmall,
                                                color = holidayColor
                                            )
                                            if (item.isHoliday) Text("تعطیل رسمی", style = MaterialTheme.typography.labelSmall, color = holidayColor, fontWeight = FontWeight.Bold)
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        item(key = "personal_occasions") {
            Card(Modifier.fillMaxWidth()) {
                Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text("مناسبت‌های شخصی", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                    if (personalOccasions.isEmpty()) {
                        EmptyState(title = "مناسبت شخصی ثبت نشده", icon = Icons.Outlined.Event)
                    } else {
                        personalOccasions.forEach { item ->
                            ListItem(
                                headlineContent = { Text(item.title) },
                                supportingContent = { Text("${item.calendar.label} · ${item.month}/${item.day} · ${formatTime(item.hour, item.minute)} · سالانه") },
                                leadingContent = { Icon(Icons.Outlined.Event, contentDescription = null) },
                                trailingContent = { IconButton(onClick = { viewModel.deleteOccasion(item.id) }) { Icon(Icons.Outlined.Delete, contentDescription = "حذف") } }
                            )
                            HorizontalDivider()
                        }
                    }
                }
            }
        }
    }
    if (showDialog) {
        OccasionDialog(
            onDismiss = { showDialog = false },
            onSave = { title, calendar, month, day, hour, minute ->
                viewModel.addOccasion(title, calendar, month, day, hour, minute)
                showDialog = false
            }
        )
    }
}

@Composable
private fun DayMediaSection(
    dateKey: String,
    mediaTags: List<LocalMediaTag>,
    onAdd: (String, String, String, List<String>) -> Unit,
    onUpdateTags: (String, List<String>) -> Unit,
    onDelete: (String) -> Unit
) {
    val context = LocalContext.current
    var pendingUris by remember { mutableStateOf<List<Uri>>(emptyList()) }
    var tagInput by remember { mutableStateOf("") }
    var editingItem by remember { mutableStateOf<LocalMediaTag?>(null) }
    var search by remember { mutableStateOf("") }
    fun stageSelection(uris: List<Uri>) { pendingUris = uris; tagInput = "" }
    val visualPicker = rememberLauncherForActivityResult(ActivityResultContracts.PickMultipleVisualMedia(50)) { uris ->
        if (uris.isNotEmpty()) stageSelection(uris)
    }
    val filePicker = rememberLauncherForActivityResult(ActivityResultContracts.OpenMultipleDocuments()) { uris ->
        if (uris.isNotEmpty()) stageSelection(uris)
    }
    val filtered = mediaTags.filter { item ->
        val q = search.trim().removePrefix("#")
        q.isBlank() || item.displayName.contains(q, true) || item.tags.any { it.contains(q, true) }
    }.sortedByDescending { it.addedAt }

    Card(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(14.dp), verticalArrangement = Arrangement.spacedBy(9.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Icon(Icons.Outlined.Collections, contentDescription = null)
                Spacer(Modifier.width(8.dp))
                Column(Modifier.weight(1f)) {
                    Text("رسانه‌ها و خاطرات این روز", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                    Text("فایل‌های پیوندخورده به تاریخ " + dateKey, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                OutlinedButton(modifier = Modifier.weight(1f), onClick = {
                    visualPicker.launch(androidx.activity.result.PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageAndVideo))
                }) {
                    Icon(Icons.Outlined.PhotoLibrary, contentDescription = null)
                    Spacer(Modifier.width(5.dp))
                    Text("تصویر و ویدیو")
                }
                OutlinedButton(modifier = Modifier.weight(1f), onClick = { filePicker.launch(arrayOf("*/*")) }) {
                    Icon(Icons.Outlined.AttachFile, contentDescription = null)
                    Spacer(Modifier.width(5.dp))
                    Text("سایر فایل‌ها")
                }
            }
            OutlinedTextField(value = search, onValueChange = { search = it }, modifier = Modifier.fillMaxWidth(), singleLine = true, label = { Text("جست‌وجو بر اساس نام یا تگ") }, leadingIcon = { Icon(Icons.Outlined.Search, contentDescription = null) })
            Text("${mediaTags.size} فایل برچسب‌گذاری‌شده", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            if (filtered.isEmpty()) {
                Text("هنوز فایلی به آرشیو اضافه نشده است. برای شروع، یکی از دو گزینه بالا را انتخاب کن.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            } else {
                filtered.forEach { item ->
                    Row(Modifier.fillMaxWidth().clickable {
                        runCatching {
                            val intent = android.content.Intent(android.content.Intent.ACTION_VIEW).apply {
                                setDataAndType(Uri.parse(item.uri), item.mimeType)
                                addFlags(android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION)
                            }
                            context.startActivity(intent)
                        }
                    }.padding(vertical = 5.dp), verticalAlignment = Alignment.CenterVertically) {
                        Icon(
                            if (item.mimeType.startsWith("image/")) Icons.Outlined.Image else if (item.mimeType.startsWith("video/")) Icons.Outlined.VideoFile else Icons.Outlined.InsertDriveFile,
                            contentDescription = null
                        )
                        Column(Modifier.weight(1f).padding(horizontal = 8.dp)) {
                            Text(item.displayName, style = MaterialTheme.typography.bodyMedium, maxLines = 1)
                            Text(if (item.tags.isEmpty()) "بدون تگ" else item.tags.joinToString("  ") { "#$it" }, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.primary, maxLines = 2)
                        }
                        IconButton(onClick = { editingItem = item; tagInput = item.tags.joinToString(", ") }) { Icon(Icons.Outlined.Edit, contentDescription = "ویرایش تگ‌ها") }
                        IconButton(onClick = { onDelete(item.id) }) { Icon(Icons.Outlined.Delete, contentDescription = "حذف از آرشیو") }
                    }
                    HorizontalDivider()
                }
            }
        }
    }

    if (pendingUris.isNotEmpty()) {
        AlertDialog(
            onDismissRequest = { pendingUris = emptyList() },
            title = { Text("برچسب‌گذاری فایل‌های انتخاب‌شده") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text("${pendingUris.size} فایل انتخاب شده است. تگ‌ها را با ویرگول جدا کن.")
                    OutlinedTextField(value = tagInput, onValueChange = { tagInput = it }, label = { Text("مثلاً خانوادگی، سفر، مدارک") }, modifier = Modifier.fillMaxWidth())
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    val tags = tagInput.split(",").map { it.trim() }.filter { it.isNotBlank() }
                    pendingUris.forEach { uri ->
                        runCatching { context.contentResolver.takePersistableUriPermission(uri, android.content.Intent.FLAG_GRANT_READ_URI_PERMISSION) }
                        val name = runCatching {
                            context.contentResolver.query(uri, arrayOf(android.provider.OpenableColumns.DISPLAY_NAME), null, null, null)?.use { cursor ->
                                if (cursor.moveToFirst()) cursor.getString(0) else null
                            }
                        }.getOrNull() ?: uri.lastPathSegment ?: "فایل"
                        val mime = context.contentResolver.getType(uri) ?: "application/octet-stream"
                        onAdd(uri.toString(), name, mime, tags)
                    }
                    pendingUris = emptyList()
                }) { Text("ذخیره در آرشیو") }
            },
            dismissButton = { TextButton(onClick = { pendingUris = emptyList() }) { Text("انصراف") } }
        )
    }

    editingItem?.let { item ->
        AlertDialog(
            onDismissRequest = { editingItem = null },
            title = { Text("ویرایش برچسب‌ها") },
            text = { OutlinedTextField(value = tagInput, onValueChange = { tagInput = it }, modifier = Modifier.fillMaxWidth(), label = { Text("تگ‌ها با ویرگول جدا شوند") }) },
            confirmButton = { TextButton(onClick = { onUpdateTags(item.id, tagInput.split(",").map { it.trim() }.filter { it.isNotBlank() }); editingItem = null }) { Text("ذخیره") } },
            dismissButton = { TextButton(onClick = { editingItem = null }) { Text("انصراف") } }
        )
    }
}

@Composable
private fun RemindersScreen(
    viewModel: ZurvanViewModel,
    modifier: Modifier = Modifier
) {
    val reminders by viewModel
        .reminders
        .collectAsStateWithLifecycle()

    var showDialog by remember {
        mutableStateOf(false)
    }

    val today = remember {
        val pair =
            AndroidCalendarEngine
                .currentPersianYearMonth()
        val model =
            AndroidCalendarEngine
                .buildPersianMonth(
                    pair.first,
                    pair.second
                )
        model.days.firstOrNull {
            it.isToday
        }?.persianKey
            ?: String.format(
                "%04d-%02d-01",
                pair.first,
                pair.second
            )
    }

    Column(
        modifier = modifier
            .fillMaxSize()
            .padding(12.dp),
        verticalArrangement =
            Arrangement.spacedBy(8.dp)
    ) {
        ScreenHeader(
            title = "یادآورها",
            actionText = "افزودن",
            onAction = {
                showDialog = true
            }
        )

        if (reminders.isEmpty()) {
            EmptyState(
                title =
                    "یادآوری ثبت نشده",
                icon =
                    Icons.Outlined.Notifications
            )
        } else {
            LazyColumn(
                verticalArrangement =
                    Arrangement.spacedBy(
                        6.dp
                    )
            ) {
                items(
                    reminders.sortedWith(
                        compareBy<LocalReminder> {
                            it.dateKey
                        }.thenBy {
                            it.hour
                        }.thenBy {
                            it.minute
                        }
                    ),
                    key = { it.id }
                ) { item ->
                    Card(
                        modifier =
                            Modifier.fillMaxWidth()
                    ) {
                        ListItem(
                            headlineContent = {
                                Text(
                                    if (
                                        item.isPrivate
                                    ) {
                                        "یادآور خصوصی"
                                    } else {
                                        item.title
                                    }
                                )
                            },
                            supportingContent = {
                                Text(
                                    item.dateKey +
                                        " · " +
                                        formatTime(
                                            item.hour,
                                            item.minute
                                        ) +
                                        " · " +
                                        item.repeatCount +
                                        " مرتبه / " +
                                        item.repeatIntervalMinutes +
                                        " دقیقه"
                                )
                            },
                            leadingContent = {
                                Icon(
                                    if (
                                        item.acknowledged
                                    ) {
                                        Icons.Outlined.CheckCircle
                                    } else {
                                        Icons.Outlined.Notifications
                                    },
                                    contentDescription =
                                        null
                                )
                            },
                            trailingContent = {
                                Row {
                                    if (
                                        !item.acknowledged
                                    ) {
                                        TextButton(
                                            onClick = {
                                                viewModel
                                                    .acknowledgeReminder(
                                                        item.id
                                                    )
                                            }
                                        ) {
                                            Text(
                                                "تأیید"
                                            )
                                        }
                                    }

                                    IconButton(
                                        onClick = {
                                            viewModel
                                                .deleteReminder(
                                                    item.id
                                                )
                                        }
                                    ) {
                                        Icon(
                                            Icons.Outlined.Delete,
                                            contentDescription =
                                                "حذف"
                                        )
                                    }
                                }
                            }
                        )
                    }
                }
            }
        }
    }

    if (showDialog) {
        ReminderDialog(
            initialDateKey = today,
            onDismiss = {
                showDialog = false
            },
            onSave = {
                    title,
                    dateKey,
                    hour,
                    minute,
                    isPrivate,
                    repeatCount,
                    repeatInterval ->
                viewModel.addReminder(
                    title,
                    dateKey,
                    hour,
                    minute,
                    isPrivate,
                    repeatCount,
                    repeatInterval
                )
                showDialog = false
            }
        )
    }
}

@Composable
private fun CompanionScreen(
    viewModel: ZurvanViewModel,
    modifier: Modifier = Modifier
) {
    val state by viewModel
        .companionState
        .collectAsStateWithLifecycle()

    val context = LocalContext.current

    var scannerMessage by remember {
        mutableStateOf<String?>(null)
    }

    val scannerOptions = remember {
        GmsBarcodeScannerOptions
            .Builder()
            .setBarcodeFormats(
                Barcode.FORMAT_QR_CODE
            )
            .enableAutoZoom()
            .build()
    }

    val scanner = remember(
        context,
        scannerOptions
    ) {
        GmsBarcodeScanning.getClient(
            context,
            scannerOptions
        )
    }

    val qrBitmap = remember(
        state.qrPayload
    ) {
        state.qrPayload?.let {
            payload ->
            runCatching {
                CompanionQrCode.generate(
                    payload,
                    720
                )
            }.getOrNull()
        }
    }

    LazyColumn(
        modifier = modifier
            .fillMaxSize()
            .padding(16.dp),
        verticalArrangement =
            Arrangement.spacedBy(12.dp),
        contentPadding =
            PaddingValues(
                bottom = 28.dp
            )
    ) {
        item {
            Text(
                "Zurvan Companion",
                style =
                    MaterialTheme
                        .typography
                        .headlineSmall
            )
        }

        item {
            Card(
                modifier =
                    Modifier.fillMaxWidth()
            ) {
                Column(
                    modifier =
                        Modifier.padding(
                            16.dp
                        ),
                    verticalArrangement =
                        Arrangement.spacedBy(
                            10.dp
                        )
                ) {
                    Text(
                        "اتصال به نرم افزار همراه (دسکتاپ - موبایل)",
                        style =
                            MaterialTheme
                                .typography
                                .titleMedium,
                        fontWeight =
                            FontWeight.Bold
                    )

                    Text(
                        "Master یک QR یک‌بارمصرف ۵ دقیقه‌ای می‌سازد. Secondary با اسکن QR روی همان شبکه محلی وصل می‌شود؛ سپس ECDH P-256 کلید جلسه را می‌سازد و تمام Sync Frameها با AES-GCM رمز می‌شوند.",
                        style =
                            MaterialTheme
                                .typography
                                .bodySmall
                    )

                    Row(
                        modifier =
                            Modifier.fillMaxWidth(),
                        horizontalArrangement =
                            Arrangement.spacedBy(
                                8.dp
                            )
                    ) {
                        Button(
                            onClick = {
                                scannerMessage =
                                    null
                                viewModel
                                    .startCompanionMaster()
                            },
                            modifier =
                                Modifier.weight(
                                    1f
                                ),
                            enabled =
                                !state.busy
                        ) {
                            Icon(
                                Icons.Outlined
                                    .QrCode2,
                                contentDescription =
                                    null
                            )
                            Spacer(
                                Modifier.width(
                                    6.dp
                                )
                            )
                            Text("Master")
                        }

                        Button(
                            onClick = {
                                scannerMessage =
                                    "دوربین QR باز شد…"

                                scanner
                                    .startScan()
                                    .addOnSuccessListener {
                                        barcode ->
                                        val raw =
                                            barcode
                                                .rawValue

                                        if (
                                            raw
                                                .isNullOrBlank()
                                        ) {
                                            scannerMessage =
                                                "QR خوانده شد ولی داده‌ای نداشت."
                                        } else {
                                            scannerMessage =
                                                "QR تأیید شد؛ در حال اتصال امن…"

                                            viewModel
                                                .joinCompanionFromQr(
                                                    raw
                                                )
                                        }
                                    }
                                    .addOnCanceledListener {
                                        scannerMessage =
                                            "اسکن QR لغو شد."
                                    }
                                    .addOnFailureListener {
                                        error ->
                                        scannerMessage =
                                            "اسکن QR انجام نشد: " +
                                                (
                                                    error
                                                        .message
                                                        ?: "خطای ناشناخته"
                                                    )
                                    }
                            },
                            modifier =
                                Modifier.weight(
                                    1f
                                ),
                            enabled =
                                !state.busy
                        ) {
                            Icon(
                                Icons.Outlined
                                    .QrCodeScanner,
                                contentDescription =
                                    null
                            )
                            Spacer(
                                Modifier.width(
                                    6.dp
                                )
                            )
                            Text("Secondary")
                        }
                    }

                    if (
                        state.mode ==
                        "master"
                    ) {
                        TextButton(
                            onClick = {
                                viewModel
                                    .stopCompanionSession()
                            }
                        ) {
                            Text(
                                "لغو جلسه Master"
                            )
                        }
                    }
                }
            }
        }

        if (
            qrBitmap != null &&
            state.qrPayload != null
        ) {
            item {
                Card(
                    modifier =
                        Modifier.fillMaxWidth()
                ) {
                    Column(
                        modifier =
                            Modifier.padding(
                                16.dp
                            ),
                        horizontalAlignment =
                            Alignment.CenterHorizontally,
                        verticalArrangement =
                            Arrangement.spacedBy(
                                10.dp
                            )
                    ) {
                        Text(
                            "این QR را در دستگاه Secondary اسکن کنید",
                            fontWeight =
                                FontWeight.SemiBold,
                            textAlign =
                                TextAlign.Center
                        )

                        Image(
                            bitmap =
                                qrBitmap
                                    .asImageBitmap(),
                            contentDescription =
                                "Zurvan Companion pairing QR",
                            modifier =
                                Modifier
                                    .size(
                                        270.dp
                                    )
                        )

                        state.pairingCode
                            ?.let {
                                Text(
                                    "کد جلسه: $it",
                                    style =
                                        MaterialTheme
                                            .typography
                                            .titleMedium,
                                    fontWeight =
                                        FontWeight.Bold
                                )
                            }

                        Text(
                            "QR پس از ۵ دقیقه یا اولین Pair موفق باطل می‌شود.",
                            style =
                                MaterialTheme
                                    .typography
                                    .bodySmall,
                            textAlign =
                                TextAlign.Center
                        )
                    }
                }
            }
        }

        item {
            Card(
                modifier =
                    Modifier.fillMaxWidth()
            ) {
                Column(
                    modifier =
                        Modifier.padding(
                            16.dp
                        ),
                    verticalArrangement =
                        Arrangement.spacedBy(
                            8.dp
                        )
                ) {
                    Row(
                        verticalAlignment =
                            Alignment.CenterVertically,
                        horizontalArrangement =
                            Arrangement.spacedBy(
                                8.dp
                            )
                    ) {
                        if (state.busy) {
                            CircularProgressIndicator(
                                modifier =
                                    Modifier.size(
                                        20.dp
                                    ),
                                strokeWidth =
                                    2.dp
                            )
                        }

                        Text(
                            state.status,
                            fontWeight =
                                FontWeight.SemiBold
                        )
                    }

                    scannerMessage
                        ?.let {
                            Text(
                                it,
                                style =
                                    MaterialTheme
                                        .typography
                                        .bodySmall
                            )
                        }

                    state.peerName
                        ?.let {
                            Text(
                                "دستگاه مقابل: $it"
                            )
                        }

                    state.sas
                        ?.let {
                            Text(
                                "کد امنیتی مشترک: $it",
                                style =
                                    MaterialTheme
                                        .typography
                                        .titleMedium,
                                fontWeight =
                                    FontWeight.Bold
                            )
                        }

                    if (
                        state.syncedItemCount >
                        0
                    ) {
                        Text(
                            "آیتم‌های اعمال‌شده: " +
                                toPersianDigits(
                                    state
                                        .syncedItemCount
                                        .toString()
                                )
                        )
                    }

                    state.error
                        ?.let {
                            Text(
                                it,
                                color =
                                    MaterialTheme
                                        .colorScheme
                                        .error,
                                style =
                                    MaterialTheme
                                        .typography
                                        .bodySmall
                            )
                        }
                }
            }
        }

        if (
            state.trustedDevices
                .isNotEmpty()
        ) {
            item {
                Text(
                    "دستگاه‌های جفت‌شده",
                    style =
                        MaterialTheme
                            .typography
                            .titleMedium,
                    fontWeight =
                        FontWeight.Bold
                )
            }

            items(
                state.trustedDevices,
                key = {
                    it.deviceId
                }
            ) {
                device ->
                Card(
                    modifier =
                        Modifier.fillMaxWidth()
                ) {
                    Column(
                        modifier =
                            Modifier.padding(
                                14.dp
                            ),
                        verticalArrangement =
                            Arrangement.spacedBy(
                                4.dp
                            )
                    ) {
                        Text(
                            device.displayName,
                            fontWeight =
                                FontWeight.SemiBold
                        )
                        Text(
                            device.platform.name +
                                " · " +
                                device.publicKeyFingerprint,
                            style =
                                MaterialTheme
                                    .typography
                                    .bodySmall
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun SettingsScreen(
    viewModel: ZurvanViewModel,
    modifier: Modifier = Modifier
) {
    val preferences by viewModel
        .uiPreferences
        .collectAsStateWithLifecycle()

    var corner by remember(
        preferences.cornerRadius
    ) {
        mutableFloatStateOf(
            preferences.cornerRadius
        )
    }

    val palette = ZurvanThemes.active.current
    val selectedElenaImage = ZurvanThemes.elenaImage.current
    val selectElenaImage = ZurvanThemes.setElenaImage.current
    val setPalette = ZurvanThemes.setActive.current
    val colorOverrides = ZurvanThemes.customColors.current
    val setColorOverride = ZurvanThemes.setCustomColor.current
    val weekdayColors = ZurvanThemes.weekdayColors.current
    val setWeekdayColor = ZurvanThemes.setWeekdayColor.current
    val context = LocalContext.current
    val occasionVisibility = ZurvanOccasionDisplay.current(context)
    val privilegedOccasions = ZurvanActivation.hasPahlaviAccess(context)
    val zodiacStyles = listOf(
        Triple("cosmic", "کیهانی کلاسیک", "✦"),
        Triple("neon", "فانتزی نورانی", "☄"),
        Triple("minimal", "مینیمال مدرن", "☾"),
        Triple("watercolor", "آبرنگی هنری", "✿"),
        Triple("mythic", "اسطوره‌ای", "♜"),
        Triple("cute_1", "کیوت ۱", "☺"),
        Triple("cute_2", "کیوت ۲", "♡"),
        Triple("cute_3", "کیوت ۳", "✿"),
        Triple("luxury", "سه‌بعدی لوکس", "✧")
    )
    val zodiacPrefs = remember(context) { context.getSharedPreferences("zurvan_zodiac", Context.MODE_PRIVATE) }
    var selectedZodiacStyle by remember { mutableStateOf(zodiacPrefs.getString("style", "cosmic")?.let { if (it == "cute") "cute_1" else it } ?: "cosmic") }
    val tabsShown = ZurvanTabConfig.visible.current
    val updateTabs = ZurvanTabConfig.update.current
    val navigateTab = ZurvanTabConfig.open.current
    val wallpaperPath = ZurvanThemes.wallpaper.current
    val setWallpaper = ZurvanThemes.setWallpaper.current
    var pickingColorFor by remember { mutableStateOf<String?>(null) }
    val refreshAppearance = ZurvanThemes.refreshAppearance.current
    var themeImportMessage by remember { mutableStateOf("") }
    val databaseScope = rememberCoroutineScope()
    var databaseStatus by remember { mutableStateOf("") }
    var databaseBusy by remember { mutableStateOf(false) }
    var backupMessage by remember { mutableStateOf("") }
    var pendingBackup by remember { mutableStateOf<String?>(null) }
    val backupMeta = remember(context) { context.getSharedPreferences("zurvan_backup_metadata", Context.MODE_PRIVATE) }
    val backupCreate = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/json")) { uri ->
        if (uri != null) {
            databaseScope.launch {
                runCatching {
                    withContext(Dispatchers.IO) {
                        val json = viewModel.exportManualBackup()
                        context.contentResolver.openOutputStream(uri, "w")?.use {
                            it.write(json.toByteArray(Charsets.UTF_8))
                            it.flush()
                        } ?: error("فایل خروجی قابل نوشتن نیست.")
                    }
                }.onSuccess {
                    val stamp = java.time.Instant.now().toString()
                    backupMeta.edit().putString("last_success_utc", stamp).apply()
                    backupMessage = "پشتیبان با موفقیت ذخیره شد: " + stamp
                }.onFailure { backupMessage = "خطای ذخیره پشتیبان: " + (it.message ?: "نامشخص") }
            }
        }
    }
    val backupOpen = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) {
            databaseScope.launch {
                runCatching {
                    withContext(Dispatchers.IO) {
                        context.contentResolver.openInputStream(uri)?.use { input ->
                            val buffer = ByteArray(8192)
                            val out = java.io.ByteArrayOutputStream()
                            while (true) {
                                val size = input.read(buffer)
                                if (size < 0) break
                                out.write(buffer, 0, size)
                                require(out.size() <= 2_000_000) { "حجم فایل پشتیبان بیش از حد مجاز است." }
                            }
                            out.toString(Charsets.UTF_8.name())
                        } ?: error("فایل پشتیبان قابل خواندن نیست.")
                    }
                }.onSuccess { pendingBackup = it }
                    .onFailure { backupMessage = "خطای خواندن فایل: " + (it.message ?: "نامشخص") }
            }
        }
    }

    val themePicker = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) {
            runCatching { ZurvanThemeImporter.import(context, uri) }
                .onSuccess { theme ->
                    refreshAppearance()
                    themeImportMessage = "تم «${theme.name}» نصب و فعال شد."
                }
                .onFailure { error -> themeImportMessage = error.message ?: "درون‌ریزی تم انجام نشد." }
        }
    }
    val imagePicker = rememberLauncherForActivityResult(ActivityResultContracts.GetContent()) { uri ->
        if (uri != null) {
            runCatching {
                val target = java.io.File(context.filesDir, "zurvan_custom_background")
                context.contentResolver.openInputStream(uri)?.use { input ->
                    target.outputStream().use { output -> input.copyTo(output) }
                } ?: error("تصویر قابل خواندن نیست")
                setWallpaper(target.absolutePath)
            }
        }
    }

    pickingColorFor?.let { colorKey ->
        ZurvanColorEditor(
            initialKey = colorKey,
            overrides = colorOverrides + weekdayColors.mapIndexed { index, color ->
                "weekday$index" to String.format(java.util.Locale.US, "#%06X", (android.graphics.Color.rgb((color.red * 255).toInt(), (color.green * 255).toInt(), (color.blue * 255).toInt())) and 0xFFFFFF)
            }.toMap(),
            defaults = palette,
            weekdayDefaults = weekdayColors,
            onApply = { key, hex ->
                if (key.startsWith("weekday")) setWeekdayColor(key.last().digitToInt(), hex)
                else setColorOverride(key, hex)
            },
            onReset = { key ->
                if (key.startsWith("weekday")) setWeekdayColor(key.last().digitToInt(), null)
                else setColorOverride(key, null)
            },
            onDismiss = { pickingColorFor = null }
        )
    }

    pendingBackup?.let { json ->
        AlertDialog(
            onDismissRequest = { pendingBackup = null },
            title = { Text("تأیید بازیابی اطلاعات") },
            text = { Text("ادغام: اطلاعات فعلی نگه داشته می‌شود و شناسه‌های جدید افزوده می‌شوند. جایگزینی: برنامه‌ها و یادداشت‌ها و یادآورها جایگزین می‌شوند. پیش از جایگزینی، از اطلاعات فعلی پشتیبان تهیه کنید.") },
            confirmButton = {
                TextButton(onClick = {
                    runCatching { viewModel.restoreManualBackup(json, merge = true) }
                        .onSuccess { backupMessage = "بازیابی با ادغام انجام شد؛ تعداد کل رکوردها: " + it }
                        .onFailure { backupMessage = "بازیابی ناموفق: " + (it.message ?: "نامشخص") }
                    pendingBackup = null
                }) { Text("ادغام") }
            },
            dismissButton = {
                Row {
                    TextButton(onClick = {
                        runCatching { viewModel.restoreManualBackup(json, merge = false) }
                            .onSuccess { backupMessage = "بازیابی با جایگزینی انجام شد؛ تعداد رکوردها: " + it }
                            .onFailure { backupMessage = "بازیابی ناموفق: " + (it.message ?: "نامشخص") }
                        pendingBackup = null
                    }) { Text("جایگزینی") }
                    TextButton(onClick = { pendingBackup = null }) { Text("انصراف") }
                }
            }
        )
    }

    var settingsCategory by rememberSaveable { mutableStateOf("home") }
    LazyColumn(
        modifier = modifier
            .fillMaxSize()
            .padding(12.dp),
        verticalArrangement =
            Arrangement.spacedBy(10.dp),
        contentPadding =
            PaddingValues(
                bottom = 24.dp
            )
    ) {

        item {
            if (settingsCategory == "home") {
                Text("تنظیمات", style = MaterialTheme.typography.headlineSmall)
                listOf(
                    Triple("appearance", "نمایش و ظاهر", "تم، رنگ، ساعت، تصویر و چیدمان"),
                    Triple("calendar", "تقویم و مناسبت‌ها", "چیدمان تاریخ و به‌روزرسانی"),
                    Triple("alerts", "صدا، اعلان‌ها و اوقات شرعی", "اذان و اعلان‌های زمانی"),
                    Triple("language", "زبان و منطقه", "زبان برنامه"),
                    Triple("security", "امنیت", "قفل برنامه و تنظیمات امنیتی"),
                    Triple("cloud", "حساب و همگام‌سازی", "ورود، مجوز حساب، XP، نشان‌ها و Zurvan Desk"),
                    Triple("zarr", "اتصال به زر", "دریافت زمان‌بندی‌ها و اعلان مستقل از برنامه زر"),
                    Triple("accessibility", "دسترس‌پذیری و زروان گویا", "گفتار به متن و متن به گفتار فارسی"),
                    Triple("about", "درباره ما", "داستان زروان، توسعه‌دهنده و سپاسگزاری")
                ).forEach { section ->
                    OutlinedCard(
                        onClick = { settingsCategory = section.first },
                        modifier = Modifier.fillMaxWidth().padding(vertical = 3.dp)
                    ) {
                        Row(Modifier.fillMaxWidth().padding(12.dp),
                            verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text(section.second, fontWeight = FontWeight.SemiBold)
                                Text(section.third, style = MaterialTheme.typography.bodySmall)
                            }
                            Icon(Icons.Outlined.ChevronLeft, contentDescription = null)
                        }
                    }
                }
            } else {
                TextButton(onClick = { settingsCategory = "home" }) {
                    Icon(Icons.Outlined.ArrowBack, contentDescription = null)
                    Text("بازگشت به دسته‌ها")
                }
            }
        }
        if (settingsCategory == "about") item {
            SettingsCard(title = "درباره زروان") {
                Text("گزارش پیشرفت توسعه", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                Text("پیشرفت کلی: در حال ارزیابی")
                Text("درصد قطعی پس از وزن‌دهی مراحل و آزمون قابلیت‌ها تعیین می‌شود.")
                Text("پیاده‌سازی‌شده: تقویم و تنظیمات، امکانات ظاهری و قاب‌های ساعت.")
                Text("در حال بررسی: پایداری ویژگی‌ها و سازگاری نسخه‌ها.")
                Text("باقی‌مانده: آزمون کامل، رفع خطاهای تأییدشده و آماده‌سازی انتشار پایدار.")
                Text("وضعیت: نسخه توسعه / آزمایشی | آخرین بررسی: ۱۴۰۵/۰۹/۱۶")
                HorizontalDivider()
                Text("زروان | زمان، به سبک زندگی تو",
                    style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
                Text("زروان فقط یک تقویم نیست؛ تلاشی است برای اینکه روزهای پرمشغله، قرارهای کوچک و آرزوهای بزرگ، همگی جای روشنی در زندگی داشته باشند. این برنامه با عشق به زبان فارسی، احترام به فرهنگ‌ها و اشتیاق به ساختن ابزاری ساده، زیبا و کاربردی شکل گرفته است.")
                HorizontalDivider()
                Text("وب‌سایت رسمی کالیا سافت",
                    style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Text(
                    "https://kaliia.ir",
                    color = MaterialTheme.colorScheme.primary,
                    modifier = Modifier.clickable {
                        runCatching {
                            context.startActivity(
                                android.content.Intent(
                                    android.content.Intent.ACTION_VIEW,
                                    Uri.parse("https://kaliia.ir")
                                )
                            )
                        }
                    }
                )
                OutlinedButton(
                    onClick = {
                        runCatching {
                            context.startActivity(
                                android.content.Intent(
                                    android.content.Intent.ACTION_VIEW,
                                    Uri.parse("https://kaliia.ir")
                                )
                            )
                        }
                    }
                ) {
                    Icon(Icons.Outlined.OpenInNew, contentDescription = null)
                    Spacer(Modifier.width(8.dp))
                    Text("بازکردن وب‌سایت کالیا سافت")
                }
                HorizontalDivider()
                Text("درباره توسعه‌دهنده",
                    style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Text("من، بهزاد، زروان را با یک باور ساده می‌سازم: فناوری وقتی ارزشمند است که در کنار دقت و کارایی، حس خوبی هم به آدم‌ها بدهد. هر جزئیات زروان حاصل یادگیری، آزمون‌وخطا و شوق بهتر کردن تجربه هر روز است؛ مسیری که با ایده‌های تازه و همراهی آدم‌های عزیز ادامه پیدا می‌کند.")
                HorizontalDivider()
                Text("با مهر و سپاس",
                    style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Text("از Elen عزیزم، برای همراهی صمیمانه، صبر و بردباری قشنگش در تمام فراز و نشیب‌های این مسیر، از ته دل سپاسگزارم. حضورت دلگرمی بزرگی است.")
                Text("از خواهر عزیزم که با ایده‌ها و نگاه خلاقانه‌اش به بهتر شدن زروان کمک کرد، صمیمانه ممنونم.")
                Text("و از همه دوستان مهربانی که با پیشنهادها، دلگرمی‌ها و همراهی‌شان کنار این پروژه بودند، به‌ویژه Zara عزیز، سپاسگزارم. سهم شما در این مسیر فراموش‌نشدنی است.")
                Text("ساخته‌شده با عشق، برای لحظه‌هایی که ارزش به‌یادماندن دارند. 💛",
                    style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "ساعت زروان") {
                ZurvanClockAppearanceSettings()
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "جهت نمایش تقویم") {
                val weekRtl = ZurvanThemes.weekRightToLeft.current
                val setWeekRtl = ZurvanThemes.setWeekRightToLeft.current
                Text("جهت نمایش ستون‌های هفته در صفحه تقویم را انتخاب کنید.")
                Row(verticalAlignment = Alignment.CenterVertically) {
                    RadioButton(selected = weekRtl, onClick = { setWeekRtl(true) })
                    Text("راست به چپ — شنبه در سمت راست",
                        modifier = Modifier.clickable { setWeekRtl(true) })
                }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    RadioButton(selected = !weekRtl, onClick = { setWeekRtl(false) })
                    Text("چپ به راست — شنبه در سمت چپ",
                        modifier = Modifier.clickable { setWeekRtl(false) })
                }
                Text("تغییر بلافاصله روی تقویم اعمال و برای اجرای بعدی ذخیره می‌شود.",
                    style = MaterialTheme.typography.bodySmall)
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "نحوه جابه‌جایی پنل‌های تقویم") {
                var panelMode by remember(context) {
                    mutableStateOf(ZurvanCalendarPanelPreferences.mode(context))
                }
                Text("نمای تقویم، ساعت و اوقات شرعی، و آب‌وهوا را به یکی از دو روش مرور کن.")
                Row(verticalAlignment = Alignment.CenterVertically) {
                    RadioButton(selected = panelMode == ZurvanCalendarPanelPreferences.SWIPE, onClick = {
                        panelMode = ZurvanCalendarPanelPreferences.SWIPE
                        ZurvanCalendarPanelPreferences.save(context, panelMode)
                    })
                    Column(Modifier.weight(1f)) {
                        Text("جابجایی با Swipe")
                        Text("با کشیدن صفحه به بالا و پایین بین سه پنل جابه‌جا شو.", style = MaterialTheme.typography.bodySmall)
                    }
                }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    RadioButton(selected = panelMode == ZurvanCalendarPanelPreferences.SMOOTH_SCROLL, onClick = {
                        panelMode = ZurvanCalendarPanelPreferences.SMOOTH_SCROLL
                        ZurvanCalendarPanelPreferences.save(context, panelMode)
                    })
                    Column(Modifier.weight(1f)) {
                        Text("اسکرول پیوسته و روان")
                        Text("هر سه پنل پشت سر هم در یک صفحه عمودی پیمایش می‌شوند.", style = MaterialTheme.typography.bodySmall)
                    }
                }
                Text("پس از انتخاب، به صفحه تقویم برگرد تا حالت جدید اعمال شود.", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "مدیریت سربرگ‌های صفحه اصلی") {
                Text("تب‌های تقویم و تنظیمات ثابت‌اند. سایر بخش‌ها را برای نوار اصلی انتخاب یا حذف کنید.")
                ZurvanTab.entries.forEach { tab ->
                    val required = tab == ZurvanTab.Calendar || tab == ZurvanTab.Settings
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Checkbox(
                            checked = tab.name in tabsShown,
                            enabled = !required,
                            onCheckedChange = { checked ->
                                updateTabs(if (checked) tabsShown + tab.name else tabsShown - tab.name)
                            }
                        )
                        Text(tab.label, modifier = Modifier.weight(1f))
                        if (tab.name !in tabsShown) {
                            TextButton(onClick = { navigateTab(tab.name) }) { Text("باز کردن") }
                        }
                    }
                }
                OutlinedButton(onClick = { updateTabs(ZurvanTabConfig.defaults) }) {
                    Text("بازگردانی پنج سربرگ پیش‌فرض")
                }
            }
        }
        if (settingsCategory == "language") item {
            val language = ZurvanLanguages.current.current
            var languageMenu by remember { mutableStateOf(false) }
            SettingsCard(title = ZurvanLanguages.text(language, "language")) {
                Text(ZurvanLanguages.text(language, "languageNote"))
                Box {
                    OutlinedButton(onClick = { languageMenu = true }) {
                        Text(ZurvanLanguages.options[language] ?: "فارسی")
                        Icon(Icons.Outlined.ArrowDropDown, contentDescription = null)
                    }
                    DropdownMenu(expanded = languageMenu, onDismissRequest = { languageMenu = false }) {
                        ZurvanLanguages.options.forEach { (code, label) ->
                            DropdownMenuItem(text = { Text(label) }, onClick = {
                                ZurvanLanguages.save(context, code)
                                languageMenu = false
                            })
                        }
                    }
                }
            }
        }

        if (settingsCategory == "calendar") item {
            SettingsCard(title = "پشتیبان‌گیری و بازیابی اطلاعات") {
                Text("پشتیبان محلی JSON شامل برنامه‌ها، وظایف، مناسبت‌های شخصی، یادداشت‌ها، یادآورها، پیوند رسانه‌ها و تنظیمات پایه است.")
                Text("فایل‌ها و ویدیوهای اصلی در پشتیبان قرار نمی‌گیرند؛ پیوند آن‌ها ممکن است پس از انتقال به دستگاه دیگر کار نکند.",
                    style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                Text("هشدار: فایل پشتیبان رمزگذاری نشده و ممکن است یادداشت‌های خصوصی داشته باشد. فقط در محل امن ذخیره کنید.",
                    style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                Text("آخرین پشتیبان موفق: " +
                    (backupMeta.getString("last_success_utc", null) ?: "هنوز ثبت نشده"),
                    style = MaterialTheme.typography.bodySmall)
                Button(onClick = {
                    backupCreate.launch("Zurvan-backup-" + java.time.LocalDate.now() + ".json")
                }) { Text("ذخیره پشتیبان دستی") }
                OutlinedButton(onClick = { backupOpen.launch(arrayOf("application/json", "text/plain", "*/*")) }) {
                    Text("بازیابی از فایل")
                }
                if (backupMessage.isNotBlank()) Text(backupMessage)
            }
        }
        if (settingsCategory == "calendar") item {
            SettingsCard(title = "نمایش مناسبت‌ها") {
                Text("انتخاب کنید کدام گروه مناسبت‌ها روی تقویم و در جزئیات روز نمایش داده شوند.")
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                    Text("نمایش مناسبت‌ها", Modifier.weight(1f))
                    Switch(checked = occasionVisibility.enabled,
                        onCheckedChange = { ZurvanOccasionDisplay.set(context, "enabled", it) })
                }
                if (occasionVisibility.enabled) {
                    listOf(
                        "persian" to ("مناسبت‌های شمسی و ملی" to occasionVisibility.persian),
                        "hijri" to ("مناسبت‌های قمری و مذهبی" to occasionVisibility.hijri),
                        "gregorian" to ("مناسبت‌های میلادی و جهانی" to occasionVisibility.gregorian)
                    ).forEach { (key, value) ->
                        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                            Text(value.first, Modifier.weight(1f))
                            Checkbox(checked = value.second,
                                onCheckedChange = { ZurvanOccasionDisplay.set(context, key, it) })
                        }
                    }
                    if (privilegedOccasions) {
                        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text("مناسبت‌های تقویم شاهنشاهی (پهلوی)")
                                Text("رویدادهای تاریخی غیررسمی؛ سال شاهنشاهی = سال شمسی + ۱۱۸۰",
                                    style = MaterialTheme.typography.bodySmall)
                            }
                            Checkbox(checked = occasionVisibility.pahlavi,
                                onCheckedChange = { ZurvanOccasionDisplay.set(context, "pahlavi", it) })
                        }
                    }
                }
                Text("این تنظیم تاریخ‌ها و مناسبت‌های ذخیره‌شده را حذف نمی‌کند.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
        if (settingsCategory == "calendar") item {
            SettingsCard(title = "رسانه و خاطرات روزانه") {
                val dayMediaEnabled = preferences.dayMediaEnabled
                Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)) {
                        Text("پیوند عکس، ویدیو و فایل به کارت روز")
                        Text("در حالت خاموش، بخش رسانه در جزئیات روز نمایش داده نمی‌شود. برای انتخاب فایل فقط از انتخاب‌گر خود سیستم استفاده می‌شود.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    Switch(checked = dayMediaEnabled, onCheckedChange = viewModel::setDayMediaEnabled)
                }
                Text(if (dayMediaEnabled) "فعال است؛ می‌توانی در جزئیات هر روز رسانه اضافه کنی." else "غیرفعال است (حالت پیش‌فرض).", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
        if (settingsCategory == "calendar") item {
            SettingsCard(title = "به‌روزرسانی پایگاه داده") {
                Text("نسخه فعلی: " + ZurvanOccasionDatabase.version(context))
                Text("این گزینه تقویم کامل سال جاری شامل مناسبت‌های رسمی، مذهبی، ملی و فرهنگی را دریافت می‌کند. داده‌ها سال‌محور هستند و با تغییر سال، نسخه همان سال دریافت می‌شود.")
                Button(enabled = !databaseBusy, onClick = {
                    databaseBusy = true
                    databaseScope.launch {
                        runCatching { ZurvanOccasionDatabase.update(context, AndroidCalendarEngine.currentPersianYearMonth().first) }
                            .onSuccess { result ->
                                ZurvanBuiltInOccasions.reload(context)
                                databaseStatus = "دریافت شد: ${result.count} مناسبت، نسخه ${result.version}. صفحه تقویم را دوباره باز کنید."
                            }
                            .onFailure { error ->
                                databaseStatus = "به‌روزرسانی ناموفق بود؛ اطلاعات قبلی حفظ شد: " + (error.message ?: "")
                            }
                        databaseBusy = false
                    }
                }) { Text(if (databaseBusy) "در حال بررسی..." else "به‌روزرسانی مناسبت‌ها") }
                if (databaseStatus.isNotBlank()) Text(databaseStatus)
            }
        }
        if (settingsCategory == "alerts") item {
            SettingsCard(title = "اوقات شرعی و اذان") {
                ZurvanPrayerSettings()
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "افزودن قالب از فایل") {
                Text("تم ساخته‌شده در Zurvan Theme Studio را از JSON یا ZIP وارد کنید.")
                Button(onClick = { themePicker.launch(arrayOf("application/json", "application/zip", "application/octet-stream", "*/*")) }) {
                    Text("درون‌ریزی تم (JSON / ZIP)")
                }
                if (themeImportMessage.isNotBlank()) Text(themeImportMessage)
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "تصویر پس‌زمینه سفارشی") {
                Button(onClick = { imagePicker.launch("image/*") }) { Text("انتخاب عکس از دستگاه") }
                if (wallpaperPath != null) {
                    Button(onClick = { setWallpaper(null) }) { Text("حذف تصویر سفارشی") }
                }
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "انتخاب رنگ عناصر") {
                Text("چرخه رنگ حرفه‌ای با پیش‌نمایش زنده برای هر بخش برنامه")
                Button(
                    onClick = { pickingColorFor = "accent" },
                    modifier = Modifier.fillMaxWidth()
                ) { Text("باز کردن پالت رنگ و پیش‌نمایش") }
                listOf(
                    "surface" to "نوار بالا",
                    "accent" to "دکمه‌ها",
                    "card" to "کارت‌ها",
                    "holiday" to "روز تعطیل",
                    "background" to "پس‌زمینه",
                    "ink" to "رنگ متن",
                    "weekday0" to "شنبه", "weekday1" to "یکشنبه", "weekday2" to "دوشنبه",
                    "weekday3" to "سه‌شنبه", "weekday4" to "چهارشنبه", "weekday5" to "پنجشنبه", "weekday6" to "جمعه"
                ).forEach { (key, label) ->
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(label)
                        TextButton(onClick = { pickingColorFor = key }) { Text("تغییر رنگ") }
                    }
                }
            }
        }

        if (settingsCategory == "security") item {
            SettingsCard(title = "قفل برنامه") {
                var lockEnabled by remember { mutableStateOf(ZurvanAppLock.enabled(context)) }
                var pin by remember { mutableStateOf("") }
                var oldPin by remember { mutableStateOf("") }
                var feedback by remember { mutableStateOf("") }
                Text(if (lockEnabled) "قفل فعال است" else "قفل غیرفعال است")
                if (lockEnabled) {
                    OutlinedTextField(
                        value = oldPin, onValueChange = { oldPin = it },
                        label = { Text("رمز فعلی") },
                        visualTransformation = androidx.compose.ui.text.input.PasswordVisualTransformation()
                    )
                    Button(onClick = {
                        if (ZurvanAppLock.remove(context, oldPin)) {
                            lockEnabled = false
                            oldPin = ""
                            feedback = "قفل غیرفعال شد."
                        } else feedback = "رمز فعلی صحیح نیست."
                    }) { Text("حذف قفل") }
                } else {
                    OutlinedTextField(
                        value = pin, onValueChange = { pin = it },
                        label = { Text("رمز جدید (حداقل ۴ کاراکتر)") },
                        visualTransformation = androidx.compose.ui.text.input.PasswordVisualTransformation()
                    )
                    Button(onClick = {
                        if (ZurvanAppLock.set(context, pin)) {
                            lockEnabled = true
                            pin = ""
                            feedback = "قفل فعال شد. هنگام باز کردن مجدد برنامه رمز لازم است."
                        } else feedback = "رمز باید حداقل ۴ کاراکتر باشد."
                    }) { Text("فعال کردن قفل") }
                }
                Text(feedback)
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "Zodiac Theme") {
                Text("سبک مستقل نمایش نمادهای برج‌های فلکی؛ جدا از تم کلی زروان.", style = MaterialTheme.typography.bodySmall)
                Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    zodiacStyles.forEach { style ->
                        val selected = selectedZodiacStyle == style.first
                        Surface(
                            modifier = Modifier.width(104.dp).clickable {
                                selectedZodiacStyle = style.first
                                zodiacPrefs.edit().putString("style", style.first).apply()
                            },
                            shape = RoundedCornerShape(13.dp),
                            color = if (selected) MaterialTheme.colorScheme.primaryContainer else MaterialTheme.colorScheme.surfaceVariant,
                            border = BorderStroke(if (selected) 2.dp else 1.dp, if (selected) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.outlineVariant)
                        ) {
                            Column(Modifier.padding(9.dp), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(5.dp)) {
                                ZodiacArtworkImage(
                                    month = AndroidCalendarEngine.currentPersianYearMonth().second,
                                    styleId = style.first,
                                    modifier = Modifier.size(68.dp)
                                )
                                Text(style.second, style = MaterialTheme.typography.labelSmall, textAlign = TextAlign.Center, maxLines = 2)
                            }
                        }
                    }
                }
            }
        }
        if (settingsCategory == "appearance") item {
            SettingsCard(title = "تم ظاهری") {
                Text("Liquid Glass · شیشه مایع: پنجره زروان نیمه‌شفاف می‌شود و محتوای برنامه پشت آن، از بخش‌های شفاف دیده می‌شود. نتیجه در گوشی‌ها و نسخه‌های مختلف اندروید ممکن است متفاوت باشد.",
                    style = MaterialTheme.typography.bodySmall)
                ZurvanThemes.presets.forEach { option ->
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        RadioButton(
                            selected = palette.id == option.id,
                            onClick = { setPalette(option.id) }
                        )
                        Text(option.label, modifier = Modifier.clickable {
                            setPalette(option.id)
                        })
                    }
                }
            }
        }

        if (settingsCategory == "appearance" && palette.id == "elena-mode") {
            item {
                SettingsCard(title = "تصاویر اختصاصی Elena Mode") {
                    Text("۱۱ تصویر در خود برنامه قرار دارند. حالت خودکار هر روز یک تصویر انتخاب می‌کند.")
                    var elenaMenu by remember { mutableStateOf(false) }
                    Box {
                        OutlinedButton(onClick = { elenaMenu = true }) {
                            Text(if (selectedElenaImage == 0) "تعویض خودکار روزانه" else "تصویر شماره $selectedElenaImage")
                        }
                        DropdownMenu(expanded = elenaMenu, onDismissRequest = { elenaMenu = false }) {
                            DropdownMenuItem(text = { Text("خودکار (هر روز)") }, onClick = { selectElenaImage(0); elenaMenu = false })
                            (1..11).forEach { imageIndex ->
                                DropdownMenuItem(text = { Text("تصویر $imageIndex") }, onClick = {
                                    selectElenaImage(imageIndex)
                                    elenaMenu = false
                                })
                            }
                        }
                    }
                }
            }
        }


        if (settingsCategory == "calendar") item {
            SettingsCard(
                title =
                    "ترتیب نمایش تقویم‌ها"
            ) {
                val order = preferences.calendarOrder
                val latestOrder by rememberUpdatedState(order)
                order.forEachIndexed { index, calendar ->
                    key(calendar) {
                        Row(
                            Modifier.fillMaxWidth().heightIn(min = 64.dp),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            var displacement by remember { mutableFloatStateOf(0f) }
                            var rowHeight by remember { mutableIntStateOf(1) }
                            Box(
                                Modifier.width(48.dp).height(64.dp)
                                    .onSizeChanged { rowHeight = it.height.coerceAtLeast(1) }
                                    .pointerInput(calendar) {
                                        detectDragGesturesAfterLongPress(
                                            onDragStart = { displacement = 0f },
                                            onDragCancel = { displacement = 0f },
                                            onDragEnd = {
                                                val current = latestOrder.toMutableList()
                                                val from = current.indexOf(calendar)
                                                if (from >= 0) {
                                                    val shift = kotlin.math.round(displacement / rowHeight).toInt()
                                                    val to = (from + shift).coerceIn(0, current.lastIndex)
                                                    if (from != to) {
                                                        current.removeAt(from)
                                                        current.add(to, calendar)
                                                        viewModel.setCalendarOrder(current)
                                                    }
                                                }
                                                displacement = 0f
                                            }
                                        ) { change, amount ->
                                            change.consume()
                                            displacement += amount.y
                                        }
                                    },
                                contentAlignment = Alignment.Center
                            ) { Text("☰", fontSize = 24.sp) }
                            Column(Modifier.weight(1f)) {
                                Text(calendar.label)
                                Text(if (index == 0) "تقویم اصلی" else "تقویم فرعی", style = MaterialTheme.typography.labelSmall)
                            }
                            Switch(
                                checked = when (index) { 0 -> true; 1 -> preferences.showSecondaryCalendar; else -> preferences.showTertiaryCalendar },
                                enabled = index != 0,
                                onCheckedChange = { viewModel.setCalendarVisibility(index, it) }
                            )
                        }
                    }
                }
                Text(
                    "تقویم اصلی همیشه نمایش داده می‌شود. این گزینه‌ها فقط نمایش تاریخ فرعی را تغییر می‌دهند.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
        }

        if (settingsCategory == "appearance") item {
            SettingsCard(
                title =
                    "گردی گوشه‌ها"
            ) {
                Text(
                    toPersianDigits(
                        corner
                            .toInt()
                            .toString()
                    ) +
                        " px"
                )

                Slider(
                    value = corner,
                    onValueChange = {
                        corner = it
                        viewModel
                            .setCornerRadius(
                                it
                            )
                    },
                    valueRange =
                        0f..32f,
                    steps = 31
                )
            }
        }

        if (settingsCategory == "appearance") item {
            SettingsCard(
                title =
                    "محل Navigation Rail"
            ) {
                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            8.dp
                        )
                ) {
                    FilterChip(
                        selected =
                            preferences
                                .railSide ==
                                "left",
                        onClick = {
                            viewModel
                                .setRailSide(
                                    "left"
                                )
                        },
                        label = {
                            Text("چپ")
                        }
                    )

                    FilterChip(
                        selected =
                            preferences
                                .railSide ==
                                "right",
                        onClick = {
                            viewModel
                                .setRailSide(
                                    "right"
                                )
                        },
                        label = {
                            Text("راست")
                        }
                    )
                }

                Text(
                    "در گوشی Bottom Navigation استفاده می‌شود؛ در تبلت و نمایشگر عریض Rail در سمت انتخابی قرار می‌گیرد.",
                    style =
                        MaterialTheme
                            .typography
                            .bodySmall
                )
            }
        }

        if (settingsCategory == "accessibility") item {
            SettingsCard(title = "ابزارهای صوتی دسترس‌پذیری") {
                ZurvanVoiceAccessibility()
            }
        }

        if (settingsCategory == "zarr") item {
            ZarrCalendarIntegrationSettings()
        }

        if (settingsCategory == "cloud") item {
            ZurvanXpAccountCard()
        }
        if (settingsCategory == "cloud") item {
            SettingsCard(
                title =
                    "Zurvan Desk"
            ) {
                Text(
                    "اتصال S3 و credentialهای ابر آروان در UI نمایش داده نمی‌شوند. کاربر فقط حساب و فایل‌های خود را مدیریت می‌کند.",
                    style =
                        MaterialTheme
                            .typography
                            .bodySmall
                )
            }
        }
    }
}

@Composable
private fun ZurvanDeskScreen(
    viewModel: ZurvanDeskViewModel,
    modifier: Modifier = Modifier
) {
    val state by viewModel.state
        .collectAsStateWithLifecycle()

    val context = LocalContext.current
    val scope = rememberCoroutineScope()

    var registerMode by remember {
        mutableStateOf(false)
    }

    var identifier by remember {
        mutableStateOf("")
    }

    var password by remember {
        mutableStateOf("")
    }

    var displayName by remember {
        mutableStateOf("")
    }

    var recoveryPhrase by remember {
        mutableStateOf("")
    }

    var renameFile by remember {
        mutableStateOf<DeskUiFile?>(null)
    }

    var renameText by remember {
        mutableStateOf("")
    }

    val filePicker =
        rememberLauncherForActivityResult(
            ActivityResultContracts
                .OpenDocument()
        ) { uri ->
            if (uri != null) {
                scope.launch {
                    val payload =
                        readUriPayload(
                            context,
                            uri
                        )

                    if (payload != null) {
                        viewModel.uploadFile(
                            displayName =
                                payload.first,
                            mimeType =
                                payload.second,
                            bytes =
                                payload.third
                        )
                    }
                }
            }
        }

    Column(
        modifier = modifier
            .fillMaxSize()
            .padding(12.dp),
        verticalArrangement =
            Arrangement.spacedBy(10.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            Surface(
                color = MaterialTheme.colorScheme.primaryContainer,
                shape = RoundedCornerShape(18.dp)
            ) {
                Icon(
                    imageVector = Icons.Outlined.Cloud,
                    contentDescription = "نماد فضای ابری زروان دسک",
                    modifier = Modifier.padding(12.dp).size(52.dp),
                    tint = MaterialTheme.colorScheme.onPrimaryContainer
                )
            }
            Column {
                Text("Zurvan Desk", style = MaterialTheme.typography.headlineSmall)
                Text(
                    "فضای ابری شخصی زروان",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
        }

        if (!state.authenticated) {
            Card(
                modifier =
                    Modifier.fillMaxWidth()
            ) {
                Column(
                    modifier =
                        Modifier.padding(
                            16.dp
                        ),
                    verticalArrangement =
                        Arrangement.spacedBy(
                            10.dp
                        )
                ) {
                    Text(
                        if (registerMode) {
                            "ساخت حساب"
                        } else {
                            "ورود به حساب"
                        },
                        style =
                            MaterialTheme
                                .typography
                                .titleMedium
                    )

                    OutlinedTextField(
                        value = identifier,
                        onValueChange = {
                            identifier = it
                        },
                        modifier =
                            Modifier
                                .fillMaxWidth(),
                        label = {
                            Text(
                                "ایمیل یا شماره"
                            )
                        },
                        singleLine = true
                    )

                    if (registerMode) {
                        OutlinedTextField(
                            value =
                                displayName,
                            onValueChange = {
                                displayName =
                                    it
                            },
                            modifier =
                                Modifier
                                    .fillMaxWidth(),
                            label = {
                                Text(
                                    "نام نمایشی"
                                )
                            },
                            singleLine =
                                true
                        )
                    }

                    OutlinedTextField(
                        value = password,
                        onValueChange = {
                            password = it
                        },
                        modifier =
                            Modifier
                                .fillMaxWidth(),
                        label = {
                            Text("رمز عبور")
                        },
                        singleLine = true
                    )

                    Button(
                        onClick = {
                            if (registerMode) {
                                viewModel
                                    .register(
                                        identifier,
                                        password,
                                        displayName
                                            .ifBlank {
                                                null
                                            }
                                    )
                            } else {
                                viewModel
                                    .login(
                                        identifier,
                                        password
                                    )
                            }
                        },
                        modifier =
                            Modifier
                                .fillMaxWidth(),
                        enabled =
                            !state.loading
                    ) {
                        Text(
                            if (registerMode) {
                                "ساخت حساب"
                            } else {
                                "ورود"
                            }
                        )
                    }

                    TextButton(
                        onClick = {
                            registerMode =
                                !registerMode
                        }
                    ) {
                        Text(
                            if (registerMode) {
                                "حساب دارم؛ ورود"
                            } else {
                                "حساب ندارم؛ ثبت‌نام"
                            }
                        )
                    }

                    Text(
                        "تنظیمات سرور و ابر آروان توسط سرویس Zurvan Desk مدیریت می‌شود و در این صفحه نمایش داده نمی‌شود.",
                        style =
                            MaterialTheme
                                .typography
                                .bodySmall
                    )
                }
            }
        } else if (state.needsRecovery) {
            Card(
                modifier =
                    Modifier.fillMaxWidth()
            ) {
                Column(
                    modifier =
                        Modifier.padding(
                            16.dp
                        ),
                    verticalArrangement =
                        Arrangement.spacedBy(
                            10.dp
                        )
                ) {
                    Text(
                        "بازیابی Vault",
                        style =
                            MaterialTheme
                                .typography
                                .titleMedium
                    )

                    Text(
                        "برای بازکردن فایل‌های رمزگذاری‌شده، عبارت بازیابی ۲۴ کلمه‌ای را وارد کنید."
                    )

                    OutlinedTextField(
                        value =
                            recoveryPhrase,
                        onValueChange = {
                            recoveryPhrase =
                                it
                        },
                        modifier =
                            Modifier
                                .fillMaxWidth(),
                        minLines = 4,
                        label = {
                            Text(
                                "عبارت بازیابی"
                            )
                        }
                    )

                    Button(
                        onClick = {
                            viewModel
                                .restoreVault(
                                    recoveryPhrase
                                )
                            recoveryPhrase = ""
                        },
                        modifier =
                            Modifier
                                .fillMaxWidth()
                    ) {
                        Text(
                            "بازیابی Vault"
                        )
                    }

                    TextButton(
                        onClick = {
                            viewModel.logout()
                        }
                    ) {
                        Text("خروج از حساب")
                    }
                }
            }
        } else {
            Row(
                modifier =
                    Modifier.fillMaxWidth(),
                verticalAlignment =
                    Alignment.CenterVertically,
                horizontalArrangement =
                    Arrangement.SpaceBetween
            ) {
                Column {
                    Text(
                        state.displayName
                            ?: state.identifier
                            ?: "حساب زروان",
                        fontWeight =
                            FontWeight.Bold
                    )

                    Text(
                        state.identifier
                            .orEmpty(),
                        style =
                            MaterialTheme
                                .typography
                                .bodySmall
                    )
                }

                Row {
                    IconButton(
                        onClick = {
                            viewModel
                                .refreshFiles()
                        }
                    ) {
                        Icon(
                            Icons.Outlined.Refresh,
                            contentDescription =
                                "بروزرسانی"
                        )
                    }

                    TextButton(
                        onClick = {
                            viewModel.logout()
                        }
                    ) {
                        Text("خروج")
                    }
                }
            }

            Button(
                onClick = {
                    filePicker.launch(
                        arrayOf("*/*")
                    )
                },
                modifier =
                    Modifier.fillMaxWidth()
            ) {
                Icon(
                    Icons.Outlined.UploadFile,
                    contentDescription =
                        null
                )
                Spacer(
                    Modifier.width(6.dp)
                )
                Text("آپلود فایل")
            }

            if (state.files.isEmpty()) {
                EmptyState(
                    title =
                        "فایلی در Zurvan Desk نیست",
                    icon =
                        Icons.Outlined.Folder
                )
            } else {
                LazyColumn(
                    modifier =
                        Modifier.weight(1f),
                    verticalArrangement =
                        Arrangement.spacedBy(
                            6.dp
                        )
                ) {
                    items(
                        state.files,
                        key = { it.id }
                    ) { file ->
                        Card(
                            modifier =
                                Modifier
                                    .fillMaxWidth()
                        ) {
                            ListItem(
                                headlineContent = {
                                    Text(
                                        file.name
                                    )
                                },
                                supportingContent = {
                                    Text(
                                        formatBytes(
                                            file.size
                                        )
                                    )
                                },
                                leadingContent = {
                                    Icon(
                                        Icons.Outlined.InsertDriveFile,
                                        contentDescription =
                                            null
                                    )
                                },
                                trailingContent = {
                                    Row {
                                        IconButton(
                                            onClick = {
                                                viewModel
                                                    .downloadToDownloads(
                                                        file
                                                    )
                                            }
                                        ) {
                                            Icon(
                                                Icons.Outlined.Download,
                                                contentDescription =
                                                    "دانلود"
                                            )
                                        }

                                        IconButton(
                                            onClick = {
                                                renameFile =
                                                    file
                                                renameText =
                                                    file.name
                                            }
                                        ) {
                                            Icon(
                                                Icons.Outlined.Edit,
                                                contentDescription =
                                                    "تغییر نام"
                                            )
                                        }

                                        IconButton(
                                            onClick = {
                                                viewModel
                                                    .deleteFile(
                                                        file
                                                    )
                                            }
                                        ) {
                                            Icon(
                                                Icons.Outlined.Delete,
                                                contentDescription =
                                                    "حذف"
                                            )
                                        }
                                    }
                                }
                            )
                        }
                    }
                }
            }
        }

        state.message?.let {
            Text(
                it,
                color =
                    MaterialTheme
                        .colorScheme
                        .primary
            )
        }

        state.error?.let {
            Text(
                it,
                color =
                    MaterialTheme
                        .colorScheme
                        .error
            )
        }

        if (state.loading) {
            LinearProgressIndicator(
                modifier =
                    Modifier.fillMaxWidth()
            )
        }
    }

    state.newRecoveryPhrase?.let {
            phrase ->
        AlertDialog(
            onDismissRequest = {},
            title = {
                Text(
                    "عبارت بازیابی ۲۴ کلمه‌ای"
                )
            },
            text = {
                Column(
                    verticalArrangement =
                        Arrangement.spacedBy(
                            8.dp
                        )
                ) {
                    Text(
                        "این عبارت فقط همین‌جا نمایش داده می‌شود. آن را آفلاین یادداشت کنید."
                    )

                    Text(
                        phrase
                            .split(" ")
                            .mapIndexed {
                                    index,
                                    word ->
                                String.format(
                                    "%02d. %s",
                                    index + 1,
                                    word
                                )
                            }
                            .joinToString(
                                "\n"
                            )
                    )
                }
            },
            confirmButton = {
                Button(
                    onClick = {
                        viewModel
                            .clearRecoveryPhraseNotice()
                    }
                ) {
                    Text(
                        "یادداشت کردم"
                    )
                }
            }
        )
    }

    renameFile?.let { file ->
        AlertDialog(
            onDismissRequest = {
                renameFile = null
            },
            title = {
                Text("تغییر نام فایل")
            },
            text = {
                OutlinedTextField(
                    value = renameText,
                    onValueChange = {
                        renameText = it
                    },
                    singleLine = true
                )
            },
            confirmButton = {
                Button(
                    onClick = {
                        viewModel.renameFile(
                            file,
                            renameText
                        )
                        renameFile = null
                    }
                ) {
                    Text("ذخیره")
                }
            },
            dismissButton = {
                TextButton(
                    onClick = {
                        renameFile = null
                    }
                ) {
                    Text("انصراف")
                }
            }
        )
    }
}

private suspend fun readUriPayload(
    context: Context,
    uri: Uri
): Triple<String, String?, ByteArray>? =
    withContext(Dispatchers.IO) {
        val resolver =
            context.contentResolver

        val name = uri.lastPathSegment
            ?.substringAfterLast('/')
            ?.ifBlank {
                "ZurvanFile"
            }
            ?: "ZurvanFile"

        val mime =
            resolver.getType(uri)

        val bytes =
            resolver.openInputStream(uri)
                ?.use {
                    it.readBytes()
                }
                ?: return@withContext null

        Triple(
            name,
            mime,
            bytes
        )
    }

@Composable
private fun PlanDialog(
    initialDateKey: String,
    onDismiss: () -> Unit,
    onSave: (
        String,
        String,
        Int,
        Int,
        String,
        Boolean,
        String,
        Int?
    ) -> Unit
) {
    val initialParts =
        initialDateKey
            .split("-")

    var title by remember {
        mutableStateOf("")
    }

    var year by remember {
        mutableStateOf(
            initialParts
                .getOrNull(0)
                .orEmpty()
        )
    }

    var month by remember {
        mutableStateOf(
            initialParts
                .getOrNull(1)
                .orEmpty()
        )
    }

    var day by remember {
        mutableStateOf(
            initialParts
                .getOrNull(2)
                .orEmpty()
        )
    }

    var hour by remember {
        mutableStateOf("09")
    }

    var minute by remember {
        mutableStateOf("00")
    }

    var kind by remember {
        mutableStateOf("event")
    }

    var isPrivate by remember {
        mutableStateOf(false)
    }
    val iconOptions = listOf("📌","📚","🎓","💼","🏥","🏃","🎨","🎵","🎉","📝","💻","🏠","✈️","⚽","🛒","💊")
    var chosenIcon by remember { mutableStateOf("📌") }
    var selfDestruct by remember { mutableStateOf(false) }
    var retentionDays by remember { mutableStateOf("7") }

    AlertDialog(
        onDismissRequest =
            onDismiss,
        title = {
            Text(
                "ثبت رویداد / کار"
            )
        },
        text = {
            Column(
                verticalArrangement =
                    Arrangement.spacedBy(
                        8.dp
                    )
            ) {
                OutlinedTextField(
                    value = title,
                    onValueChange = {
                        title = it
                    },
                    modifier =
                        Modifier.fillMaxWidth(),
                    label = {
                        Text("عنوان")
                    }
                )

                SeparateDateFields(
                    year = year,
                    month = month,
                    day = day,
                    onYear = {
                        year = it
                    },
                    onMonth = {
                        month = it
                    },
                    onDay = {
                        day = it
                    }
                )

                SeparateTimeFields(
                    hour = hour,
                    minute = minute,
                    onHour = {
                        hour = it
                    },
                    onMinute = {
                        minute = it
                    }
                )

                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            8.dp
                        )
                ) {
                    FilterChip(
                        selected =
                            kind == "event",
                        onClick = {
                            kind = "event"
                        },
                        label = {
                            Text("رویداد")
                        }
                    )

                    FilterChip(
                        selected =
                            kind == "task",
                        onClick = {
                            kind = "task"
                        },
                        label = {
                            Text("کار")
                        }
                    )
                }

                if (kind == "event") {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(checked = selfDestruct, onCheckedChange = { selfDestruct = it })
                        Text("حذف خودکار پس از رویداد")
                    }
                    if (selfDestruct) {
                        OutlinedTextField(
                            value = retentionDays,
                            onValueChange = { value -> retentionDays = value.filter(Char::isDigit).take(4) },
                            label = { Text("چند روز پس از زمان رویداد حذف شود؟ (۰ تا ۳۶۵۰)") },
                            modifier = Modifier.fillMaxWidth(),
                            singleLine = true
                        )
                        Text("با پایان مهلت، هنگام اجرای برنامه، رویداد از حافظه محلی حذف می‌شود.",
                            style = MaterialTheme.typography.bodySmall)
                    }
                }
                Text("نماد برنامه روی کارت روز")
                androidx.compose.foundation.lazy.LazyRow(horizontalArrangement = Arrangement.spacedBy(5.dp)) {
                    items(iconOptions) { symbol ->
                        FilterChip(selected = chosenIcon == symbol,
                            onClick = { chosenIcon = symbol }, label = { Text(symbol) })
                    }
                }

                Row(
                    verticalAlignment =
                        Alignment.CenterVertically
                ) {
                    Checkbox(
                        checked =
                            isPrivate,
                        onCheckedChange = {
                            isPrivate = it
                        }
                    )
                    Text("خصوصی")
                }
            }
        },
        confirmButton = {
            Button(
                onClick = {
                    if (title.isNotBlank() && (!selfDestruct || kind != "event" || (retentionDays.toIntOrNull()?.let { it in 0..3650 } == true))) {
                        onSave(
                            title,
                            dateKey(
                                year,
                                month,
                                day
                            ),
                            hour
                                .toIntOrNull()
                                ?.coerceIn(
                                    0,
                                    23
                                )
                                ?: 9,
                            minute
                                .toIntOrNull()
                                ?.coerceIn(
                                    0,
                                    59
                                )
                                ?: 0,
                            kind,
                            isPrivate,
                            chosenIcon,
                            if (kind == "event" && selfDestruct) retentionDays.toIntOrNull() else null
                        )
                    }
                }
            ) {
                Text("ثبت")
            }
        },
        dismissButton = {
            TextButton(
                onClick = onDismiss
            ) {
                Text("انصراف")
            }
        }
    )
}

@Composable
private fun ReminderDialog(
    initialDateKey: String,
    onDismiss: () -> Unit,
    onSave: (
        String,
        String,
        Int,
        Int,
        Boolean,
        Int,
        Int
    ) -> Unit
) {
    val parts =
        initialDateKey.split("-")

    var title by remember {
        mutableStateOf("")
    }

    var year by remember {
        mutableStateOf(
            parts
                .getOrNull(0)
                .orEmpty()
        )
    }

    var month by remember {
        mutableStateOf(
            parts
                .getOrNull(1)
                .orEmpty()
        )
    }

    var day by remember {
        mutableStateOf(
            parts
                .getOrNull(2)
                .orEmpty()
        )
    }

    var hour by remember {
        mutableStateOf("09")
    }

    var minute by remember {
        mutableStateOf("00")
    }

    var repeatCount by remember {
        mutableStateOf("3")
    }

    var repeatInterval by remember {
        mutableStateOf("5")
    }

    var isPrivate by remember {
        mutableStateOf(false)
    }

    AlertDialog(
        onDismissRequest =
            onDismiss,
        title = {
            Text("ثبت یادآور")
        },
        text = {
            Column(
                verticalArrangement =
                    Arrangement.spacedBy(
                        8.dp
                    )
            ) {
                OutlinedTextField(
                    value = title,
                    onValueChange = {
                        title = it
                    },
                    modifier =
                        Modifier.fillMaxWidth(),
                    label = {
                        Text("عنوان")
                    }
                )

                SeparateDateFields(
                    year,
                    month,
                    day,
                    { year = it },
                    { month = it },
                    { day = it }
                )

                SeparateTimeFields(
                    hour,
                    minute,
                    { hour = it },
                    { minute = it }
                )

                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            8.dp
                        )
                ) {
                    OutlinedTextField(
                        value =
                            repeatCount,
                        onValueChange = {
                            repeatCount = it
                        },
                        modifier =
                            Modifier.weight(1f),
                        label = {
                            Text(
                                "تعداد هشدار"
                            )
                        }
                    )

                    OutlinedTextField(
                        value =
                            repeatInterval,
                        onValueChange = {
                            repeatInterval = it
                        },
                        modifier =
                            Modifier.weight(1f),
                        label = {
                            Text(
                                "فاصله دقیقه"
                            )
                        }
                    )
                }

                Row(
                    verticalAlignment =
                        Alignment.CenterVertically
                ) {
                    Checkbox(
                        checked =
                            isPrivate,
                        onCheckedChange = {
                            isPrivate = it
                        }
                    )
                    Text(
                        "خصوصی؛ متن اعلان مخفی شود"
                    )
                }
            }
        },
        confirmButton = {
            Button(
                onClick = {
                    if (title.isNotBlank()) {
                        onSave(
                            title,
                            dateKey(
                                year,
                                month,
                                day
                            ),
                            hour
                                .toIntOrNull()
                                ?.coerceIn(
                                    0,
                                    23
                                )
                                ?: 9,
                            minute
                                .toIntOrNull()
                                ?.coerceIn(
                                    0,
                                    59
                                )
                                ?: 0,
                            isPrivate,
                            repeatCount
                                .toIntOrNull()
                                ?.coerceIn(
                                    1,
                                    20
                                )
                                ?: 3,
                            repeatInterval
                                .toIntOrNull()
                                ?.coerceIn(
                                    1,
                                    1440
                                )
                                ?: 5
                        )
                    }
                }
            ) {
                Text("ثبت")
            }
        },
        dismissButton = {
            TextButton(
                onClick = onDismiss
            ) {
                Text("انصراف")
            }
        }
    )
}

@Composable
private fun OccasionDialog(
    onDismiss: () -> Unit,
    onSave: (
        String,
        CalendarPriority,
        Int,
        Int,
        Int,
        Int
    ) -> Unit
) {
    var title by remember {
        mutableStateOf("")
    }

    var calendar by remember {
        mutableStateOf(
            CalendarPriority.PERSIAN
        )
    }

    var month by remember {
        mutableStateOf("1")
    }

    var day by remember {
        mutableStateOf("1")
    }

    var hour by remember {
        mutableStateOf("09")
    }

    var minute by remember {
        mutableStateOf("00")
    }

    val validAnnualDate = ZurvanBuiltInOccasions.validAnnualDate(
        calendar, month.toIntOrNull() ?: -1, day.toIntOrNull() ?: -1
    )

    AlertDialog(
        onDismissRequest =
            onDismiss,
        title = {
            Text("ثبت مناسبت")
        },
        text = {
            Column(
                verticalArrangement =
                    Arrangement.spacedBy(
                        8.dp
                    )
            ) {
                OutlinedTextField(
                    value = title,
                    onValueChange = {
                        title = it
                    },
                    modifier =
                        Modifier.fillMaxWidth(),
                    label = {
                        Text("عنوان")
                    }
                )

                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            4.dp
                        )
                ) {
                    CalendarPriority
                        .entries
                        .forEach {
                            FilterChip(
                                selected =
                                    calendar ==
                                        it,
                                onClick = {
                                    calendar =
                                        it
                                },
                                label = {
                                    Text(
                                        it.label
                                    )
                                }
                            )
                        }
                }

                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            8.dp
                        )
                ) {
                    OutlinedTextField(
                        value = month,
                        onValueChange = {
                            month = it
                        },
                        modifier =
                            Modifier.weight(1f),
                        label = {
                            Text("ماه")
                        }
                    )

                    OutlinedTextField(
                        value = day,
                        onValueChange = {
                            day = it
                        },
                        modifier =
                            Modifier.weight(1f),
                        label = {
                            Text("روز")
                        }
                    )
                }

                SeparateTimeFields(
                    hour,
                    minute,
                    { hour = it },
                    { minute = it }
                )
                if (!validAnnualDate) {
                    Text("ماه یا روز در تقویم انتخاب‌شده معتبر نیست.",
                        color = MaterialTheme.colorScheme.error)
                } else if (calendar == CalendarPriority.PERSIAN &&
                    month.toIntOrNull() == 12 && day.toIntOrNull() == 30) {
                    Text("۳۰ اسفند فقط در سال‌های کبیسه نمایش داده می‌شود.")
                } else if (calendar == CalendarPriority.GREGORIAN &&
                    month.toIntOrNull() == 2 && day.toIntOrNull() == 29) {
                    Text("۲۹ فوریه فقط در سال‌های کبیسه نمایش داده می‌شود.")
                }
            }
        },
        confirmButton = {
            Button(
                enabled = title.isNotBlank() && validAnnualDate,
                onClick = {
                    if (title.isNotBlank() && validAnnualDate) {
                        onSave(
                            title,
                            calendar,
                            month
                                .toIntOrNull()
                                ?.coerceIn(
                                    1,
                                    12
                                )
                                ?: 1,
                            day
                                .toIntOrNull()
                                ?.coerceIn(
                                    1,
                                    31
                                )
                                ?: 1,
                            hour
                                .toIntOrNull()
                                ?.coerceIn(
                                    0,
                                    23
                                )
                                ?: 9,
                            minute
                                .toIntOrNull()
                                ?.coerceIn(
                                    0,
                                    59
                                )
                                ?: 0
                        )
                    }
                }
            ) {
                Text("ثبت")
            }
        },
        dismissButton = {
            TextButton(
                onClick = onDismiss
            ) {
                Text("انصراف")
            }
        }
    )
}

@Composable
private fun JumpToDateDialog(
    onDismiss: () -> Unit,
    onJump: (
        AndroidDateConversion
    ) -> Unit
) {
    var calendar by remember {
        mutableStateOf(
            CalendarPriority.PERSIAN
        )
    }

    var year by remember {
        mutableStateOf("1405")
    }

    var month by remember {
        mutableStateOf("1")
    }

    var day by remember {
        mutableStateOf("1")
    }

    var error by remember {
        mutableStateOf<String?>(null)
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        title = {
            Text("پرش به تاریخ")
        },
        text = {
            Column(
                verticalArrangement =
                    Arrangement.spacedBy(
                        8.dp
                    )
            ) {
                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            4.dp
                        )
                ) {
                    CalendarPriority
                        .entries
                        .forEach {
                            FilterChip(
                                selected =
                                    calendar ==
                                        it,
                                onClick = {
                                    calendar =
                                        it
                                },
                                label = {
                                    Text(
                                        it.label
                                    )
                                }
                            )
                        }
                }

                SeparateDateFields(
                    year,
                    month,
                    day,
                    { year = it },
                    { month = it },
                    { day = it }
                )

                error?.let {
                    Text(
                        it,
                        color =
                            MaterialTheme
                                .colorScheme
                                .error
                    )
                }
            }
        },
        confirmButton = {
            Button(
                onClick = {
                    try {
                        val result =
                            AndroidCalendarEngine
                                .convert(
                                    calendar,
                                    year
                                        .toInt(),
                                    month
                                        .toInt(),
                                    day
                                        .toInt()
                                )
                        onJump(result)
                    } catch (_: Exception) {
                        error =
                            "تاریخ واردشده معتبر نیست."
                    }
                }
            ) {
                Text("پرش")
            }
        },
        dismissButton = {
            TextButton(
                onClick = onDismiss
            ) {
                Text("انصراف")
            }
        }
    )
}

@Composable
private fun DateConverterDialog(
    onDismiss: () -> Unit
) {
    var calendar by remember {
        mutableStateOf(
            CalendarPriority.PERSIAN
        )
    }

    var year by remember {
        mutableStateOf("1405")
    }

    var month by remember {
        mutableStateOf("1")
    }

    var day by remember {
        mutableStateOf("1")
    }

    var result by remember {
        mutableStateOf<
            AndroidDateConversion?
        >(null)
    }

    var error by remember {
        mutableStateOf<String?>(null)
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        title = {
            Text("مبدل تاریخ")
        },
        text = {
            Column(
                verticalArrangement =
                    Arrangement.spacedBy(
                        8.dp
                    )
            ) {
                Row(
                    horizontalArrangement =
                        Arrangement.spacedBy(
                            4.dp
                        )
                ) {
                    CalendarPriority
                        .entries
                        .forEach {
                            FilterChip(
                                selected =
                                    calendar ==
                                        it,
                                onClick = {
                                    calendar =
                                        it
                                },
                                label = {
                                    Text(
                                        it.label
                                    )
                                }
                            )
                        }
                }

                SeparateDateFields(
                    year,
                    month,
                    day,
                    { year = it },
                    { month = it },
                    { day = it }
                )

                Button(
                    onClick = {
                        try {
                            result =
                                AndroidCalendarEngine
                                    .convert(
                                        calendar,
                                        year
                                            .toInt(),
                                        month
                                            .toInt(),
                                        day
                                            .toInt()
                                    )
                            error = null
                        } catch (_: Exception) {
                            result = null
                            error =
                                "تاریخ واردشده معتبر نیست."
                        }
                    },
                    modifier =
                        Modifier.fillMaxWidth()
                ) {
                    Text("تبدیل")
                }

                result?.let {
                    Card(
                        modifier =
                            Modifier
                                .fillMaxWidth()
                    ) {
                        Column(
                            modifier =
                                Modifier.padding(
                                    12.dp
                                ),
                            verticalArrangement =
                                Arrangement.spacedBy(
                                    5.dp
                                )
                        ) {
                            Text(
                                "شمسی: " +
                                    toPersianDigits(
                                        it.persianYear
                                            .toString()
                                    ) +
                                    "/" +
                                    toPersianDigits(
                                        it.persianMonth
                                            .toString()
                                    ) +
                                    "/" +
                                    toPersianDigits(
                                        it.persianDay
                                            .toString()
                                    )
                            )

                            Text(
                                "میلادی: " +
                                    it.gregorianYear +
                                    "/" +
                                    it.gregorianMonth +
                                    "/" +
                                    it.gregorianDay
                            )

                            Text(
                                "قمری: " +
                                    toArabicDigits(
                                        it.hijriYear
                                            .toString()
                                    ) +
                                    "/" +
                                    toArabicDigits(
                                        it.hijriMonth
                                            .toString()
                                    ) +
                                    "/" +
                                    toArabicDigits(
                                        it.hijriDay
                                            .toString()
                                    )
                            )
                        }
                    }
                }

                error?.let {
                    Text(
                        it,
                        color =
                            MaterialTheme
                                .colorScheme
                                .error
                    )
                }
            }
        },
        confirmButton = {
            TextButton(
                onClick = onDismiss
            ) {
                Text("بستن")
            }
        }
    )
}

@Composable
private fun SeparateDateFields(
    year: String,
    month: String,
    day: String,
    onYear: (String) -> Unit,
    onMonth: (String) -> Unit,
    onDay: (String) -> Unit
) {
    Row(
        horizontalArrangement =
            Arrangement.spacedBy(6.dp)
    ) {
        OutlinedTextField(
            value = year,
            onValueChange = onYear,
            modifier =
                Modifier.weight(1.3f),
            label = {
                Text("سال")
            }
        )

        OutlinedTextField(
            value = month,
            onValueChange = onMonth,
            modifier =
                Modifier.weight(1f),
            label = {
                Text("ماه")
            }
        )

        OutlinedTextField(
            value = day,
            onValueChange = onDay,
            modifier =
                Modifier.weight(1f),
            label = {
                Text("روز")
            }
        )
    }
}

@Composable
private fun SeparateTimeFields(
    hour: String,
    minute: String,
    onHour: (String) -> Unit,
    onMinute: (String) -> Unit
) {
    Row(
        horizontalArrangement =
            Arrangement.spacedBy(8.dp)
    ) {
        OutlinedTextField(
            value = hour,
            onValueChange = onHour,
            modifier =
                Modifier.weight(1f),
            label = {
                Text("ساعت")
            }
        )

        OutlinedTextField(
            value = minute,
            onValueChange = onMinute,
            modifier =
                Modifier.weight(1f),
            label = {
                Text("دقیقه")
            }
        )
    }
}

@Composable
private fun ScreenHeader(
    title: String,
    actionText: String,
    onAction: () -> Unit
) {
    Row(
        modifier =
            Modifier.fillMaxWidth(),
        verticalAlignment =
            Alignment.CenterVertically,
        horizontalArrangement =
            Arrangement.SpaceBetween
    ) {
        Text(
            title,
            style =
                MaterialTheme
                    .typography
                    .headlineSmall
        )

        Button(
            onClick = onAction
        ) {
            Icon(
                Icons.Outlined.Add,
                contentDescription = null
            )
            Spacer(
                Modifier.width(4.dp)
            )
            Text(actionText)
        }
    }
}

@Composable
private fun SectionTitle(
    text: String
) {
    Text(
        text,
        style =
            MaterialTheme
                .typography
                .titleMedium,
        fontWeight =
            FontWeight.SemiBold
    )
}

@Composable
private fun EmptyState(
    title: String,
    icon:
        androidx.compose.ui.graphics.vector.ImageVector
) {
    Column(
        modifier =
            Modifier.fillMaxWidth(),
        horizontalAlignment =
            Alignment.CenterHorizontally,
        verticalArrangement =
            Arrangement.spacedBy(
                8.dp
            )
    ) {
        Icon(
            icon,
            contentDescription = null,
            modifier =
                Modifier.size(48.dp)
        )
        Text(title)
    }
}

@Composable
private fun SettingsCard(
    title: String,
    content: @Composable ColumnScope.() -> Unit
) {
    var expanded by rememberSaveable(title) { mutableStateOf(false) }
    val symbol = when {
        title.contains("تم") || title.contains("رنگ") || title.contains("قالب") -> "🎨"
        title.contains("اذان") || title.contains("شرعی") -> "🕌"
        title.contains("زبان") -> "🌐"
        title.contains("لایسنس") -> "🔑"
        title.contains("قفل") || title.contains("امنیت") -> "🔒"
        title.contains("تصویر") -> "🖼️"
        title.contains("تقویم") || title.contains("هفته") -> "📅"
        title.contains("اعلان") || title.contains("یادآور") -> "🔔"
        title.contains("Navigation") -> "↔️"
        else -> "⚙️"
    }
    val glass = ZurvanThemes.active.current.id == "liquid-glass"
    Card(modifier = Modifier.fillMaxWidth(),
        shape = MaterialTheme.shapes.medium,
        border = if (glass) BorderStroke(1.5.dp, androidx.compose.ui.graphics.Brush.linearGradient(listOf(Color.White.copy(alpha = 0.94f), Color(0x557FC3EF), Color.White.copy(alpha = 0.27f)))) else null,
        colors = CardDefaults.cardColors(containerColor =
            if (glass) Color.White.copy(alpha = 0.37f)
            else MaterialTheme.colorScheme.surfaceVariant)
    ) {
        Column(
            Modifier.background(
                if (glass) androidx.compose.ui.graphics.Brush.verticalGradient(listOf(
                    Color.White.copy(alpha = 0.23f),
                    Color(0x1484BDDF),
                    Color.White.copy(alpha = 0.03f)
                )) else androidx.compose.ui.graphics.Brush.verticalGradient(listOf(Color.Transparent, Color.Transparent))
            ).padding(12.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Row(
                modifier = Modifier.fillMaxWidth().clickable { expanded = !expanded }.padding(4.dp),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                Text(symbol, style = MaterialTheme.typography.titleLarge)
                Text(title, modifier = Modifier.weight(1f),
                    style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                Icon(
                    if (expanded) Icons.Outlined.ExpandLess else Icons.Outlined.ExpandMore,
                    contentDescription = if (expanded) "بستن بخش" else "باز کردن بخش"
                )
            }
            if (expanded) {
                HorizontalDivider()
                content()
            }
        }
    }
}

private fun dateKey(
    year: String,
    month: String,
    day: String
): String {
    val y =
        year.toIntOrNull()
            ?: 1400
    val m =
        month.toIntOrNull()
            ?.coerceIn(
                1,
                12
            )
            ?: 1
    val d =
        day.toIntOrNull()
            ?.coerceIn(
                1,
                31
            )
            ?: 1

    return String.format(
        "%04d-%02d-%02d",
        y,
        m,
        d
    )
}

private fun formatTime(
    hour: Int,
    minute: Int
): String = String.format(
    "%02d:%02d",
    hour,
    minute
)

private fun formatBytes(
    value: Long
): String = when {
    value >= 1024L * 1024L ->
        String.format(
            "%.1f MB",
            value /
                (1024.0 * 1024.0)
        )

    value >= 1024L ->
        String.format(
            "%.1f KB",
            value / 1024.0
        )

    else ->
        value.toString() +
            " B"
}

private fun toPersianDigits(
    value: String
): String =
    value
        .replace('0', '۰')
        .replace('1', '۱')
        .replace('2', '۲')
        .replace('3', '۳')
        .replace('4', '۴')
        .replace('5', '۵')
        .replace('6', '۶')
        .replace('7', '۷')
        .replace('8', '۸')
        .replace('9', '۹')

private fun toArabicDigits(
    value: String
): String =
    value
        .replace('0', '٠')
        .replace('1', '١')
        .replace('2', '٢')
        .replace('3', '٣')
        .replace('4', '٤')
        .replace('5', '٥')
        .replace('6', '٦')
        .replace('7', '٧')
        .replace('8', '٨')
        .replace('9', '٩')

@Composable
private fun ZurvanBadgeDashboard(name: String, identifier: String) {
    val navy = Color(0xFF14172E)
    val card = Color(0xFF222544)
    val gold = Color(0xFFF4C75C)
    val violet = Color(0xFFAA8CFF)
    val muted = Color(0xFFB7B8D2)
    Column(
        modifier = Modifier.fillMaxWidth().background(navy, RoundedCornerShape(24.dp))
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Surface(color = card, shape = RoundedCornerShape(50), border = BorderStroke(1.dp, gold)) {
                Icon(Icons.Outlined.Person, null, Modifier.padding(13.dp).size(36.dp), tint = gold)
            }
            Column {
                Text(name, color = Color.White, fontWeight = FontWeight.Bold, style = MaterialTheme.typography.titleLarge)
                Text(identifier, color = muted, style = MaterialTheme.typography.bodySmall)
                Text("سطح: در انتظار دریافت", color = violet, style = MaterialTheme.typography.labelMedium)
            }
        }
        Row(
            Modifier.fillMaxWidth().background(card, RoundedCornerShape(16.dp)).padding(vertical = 12.dp),
            horizontalArrangement = Arrangement.SpaceEvenly
        ) {
            listOf(Triple("★", "XP", "—"), Triple("◈", "Silver", "—"), Triple("♧", "دعوت موفق", "—")).forEach { item ->
                Column(horizontalAlignment = Alignment.CenterHorizontally) {
                    Text(item.first, color = gold, style = MaterialTheme.typography.titleLarge)
                    Text(item.second, color = muted, style = MaterialTheme.typography.labelSmall)
                    Text(item.third, color = Color.White, fontWeight = FontWeight.Bold)
                }
            }
        }
        Column(Modifier.fillMaxWidth().background(card, RoundedCornerShape(18.dp)).padding(12.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Text("🏅 نشان‌ها (Badge)", color = Color.White, fontWeight = FontWeight.Bold)
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceEvenly) {
                listOf("📅" to "کاربر فعال", "✦" to "کاوشگر", "♧" to "دعوت‌کننده", "♛" to "عضو ویژه").forEach { (symbol, label) ->
                    Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.weight(1f)) {
                        Text(symbol, fontSize = 25.sp, color = gold)
                        Text(label, color = muted, fontSize = 10.sp, textAlign = TextAlign.Center)
                    }
                }
            }
            Text("وضعیت دریافت نشان‌ها هنوز به حساب متصل نشده است.", color = muted,
                style = MaterialTheme.typography.bodySmall)
        }
        Column(Modifier.fillMaxWidth().background(card, RoundedCornerShape(18.dp)).padding(12.dp),
            verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("دعوت از دوستان", color = Color.White, fontWeight = FontWeight.Bold)
            Text("کد معرف: در انتظار دریافت از سرور", color = gold)
            Text("۱۰۰ XP برای هر دعوت موفق · Premium Silver برای هر ۱۵ دعوت موفق",
                color = muted, style = MaterialTheme.typography.bodySmall)
        }
    }
}

@Composable
private fun ZurvanXpAccountCard() {
    val context = LocalContext.current
    val client = remember(context) { ZurvanXpClient(context) }
    val scope = rememberCoroutineScope()
    var email by remember { mutableStateOf(client.signedInEmail.orEmpty()) }
    var password by remember { mutableStateOf("") }
    var loggedIn by remember { mutableStateOf(client.signedInEmail != null) }
    var busy by remember { mutableStateOf(false) }
    var message by remember { mutableStateOf("") }
    var progress by remember { mutableStateOf<org.json.JSONObject?>(null) }
    var achievements by remember { mutableStateOf<org.json.JSONObject?>(null) }
    LaunchedEffect(loggedIn) {
        if (loggedIn) {
            runCatching { client.progress() }
                .onSuccess { progress = it }
                .onFailure { message = "دریافت اطلاعات امتیاز ناموفق بود." }
            runCatching { client.achievementStatus() }
                .onSuccess { achievements = it }
                .onFailure { message = "دریافت نشان‌ها موقتاً در دسترس نیست." }
        }
    }
    SettingsCard(title = "حساب زروان، فعال‌سازی و نشان‌ها") {
        if (!loggedIn) {
            Text("با حساب تأییدشده وارد شوید؛ فعال‌سازی از وضعیت مجوز معتبر سرور انجام می‌شود.")
            OutlinedTextField(value=email,onValueChange={email=it},
                label={Text("ایمیل حساب")},modifier=Modifier.fillMaxWidth(),singleLine=true)
            OutlinedTextField(value=password,onValueChange={password=it},
                label={Text("رمز عبور")},modifier=Modifier.fillMaxWidth(),
                visualTransformation=androidx.compose.ui.text.input.PasswordVisualTransformation(),
                singleLine=true)
            Row(horizontalArrangement=Arrangement.spacedBy(8.dp)) {
                Button(onClick={
                    busy=true
                    scope.launch {
                        runCatching { client.signIn(email,password) }.onSuccess {
                            loggedIn=true; progress=it; message="ورود انجام شد."
                        }.onFailure { message="ورود ناموفق بود. ایمیل، رمز یا تأیید حساب را بررسی کنید." }
                        password="";busy=false
                    }
                },enabled=!busy && email.isNotBlank() && password.isNotBlank()) { Text("ورود") }
                OutlinedButton(onClick={
                    busy=true
                    scope.launch {
                        runCatching { client.signUp(email,password) }.onSuccess {
                            loggedIn=it; message=if(it) "ثبت‌نام انجام شد." else
                                "ایمیل تأیید ارسال شد؛ پس از تأیید وارد شوید."
                        }.onFailure { message="ثبت‌نام ناموفق بود." }
                        password="";busy=false
                    }
                },enabled=!busy && email.isNotBlank() && password.length>=8) { Text("ثبت‌نام") }
            }
        } else {
            Text(email,fontWeight=FontWeight.Bold)
            val serverActive = ZurvanAccountEntitlement.canWrite
            Text(
                if (serverActive) "مجوز حساب: فعال ✓"
                else "مجوز حساب: هنوز توسط سرور فعال تأیید نشده است",
                color = if (serverActive) MaterialTheme.colorScheme.primary
                    else MaterialTheme.colorScheme.onSurfaceVariant
            )
            val profile=progress?.optJSONObject("profile")
            val referral=progress?.optJSONObject("referral")
            val stats=listOf(
                "XP" to (profile?.optString("total_xp") ?: "—"),
                "Silver" to (if(referral?.optJSONObject("current_silver")!=null) "فعال" else "—"),
                "دعوت موفق" to (referral?.optString("successful") ?: "—")
            )
            Text("سطح: " + (profile?.optString("level_title") ?: "در حال دریافت"),
                color=MaterialTheme.colorScheme.primary)
            Row(Modifier.fillMaxWidth(),horizontalArrangement=Arrangement.SpaceEvenly) {
                stats.forEach { (label,value) ->
                    Column(horizontalAlignment=Alignment.CenterHorizontally) {
                        Text(label,style=MaterialTheme.typography.labelSmall)
                        Text(value,fontWeight=FontWeight.Bold)
                    }
                }
            }
            Text("🏅 نشان‌های زروان",fontWeight=FontWeight.Bold)
            val badges=achievements?.optJSONArray("badges")
            if (badges != null) {
                val items = (0 until badges.length()).mapNotNull { badges.optJSONObject(it) }
                items.chunked(3).forEach { group ->
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.spacedBy(8.dp)
                    ) {
                        group.forEach { badge ->
                            val earned = badge.optBoolean("earned")
                            val ink = if (earned) MaterialTheme.colorScheme.primary
                                else MaterialTheme.colorScheme.onSurfaceVariant.copy(alpha = 0.45f)
                            Column(
                                modifier = Modifier.weight(1f),
                                horizontalAlignment = Alignment.CenterHorizontally
                            ) {
                                Box(
                                    modifier = Modifier.size(76.dp),
                                    contentAlignment = Alignment.Center
                                ) {
                                    Text("⬡", fontSize = 67.sp, color = ink)
                                    Text(
                                        if (earned) badge.optString("icon", "★") else "🔒",
                                        fontSize = 23.sp
                                    )
                                }
                                Text(
                                    badge.optString("name_fa", "نشان"),
                                    color = ink,
                                    style = MaterialTheme.typography.labelSmall,
                                    textAlign = TextAlign.Center
                                )
                            }
                        }
                        repeat(3 - group.size) { Spacer(Modifier.weight(1f)) }
                    }
                }
            } else Text("در حال دریافت نشان‌ها")
            Text("دعوت از دوستان",fontWeight=FontWeight.Bold)
            val code=referral?.optString("identifier").orEmpty()
            Text("کد معرف: " + code.ifBlank { "هنوز دریافت نشده" })
            if(code.isNotBlank()) {
                OutlinedButton(onClick={
                    val clipboard=context.getSystemService(Context.CLIPBOARD_SERVICE)
                        as android.content.ClipboardManager
                    clipboard.setPrimaryClip(android.content.ClipData.newPlainText("کد دعوت زروان",code))
                    message="کد دعوت کپی شد."
                }) { Text("کپی کد") }
            }
            Text("هر دعوت موفق: ۱۰۰ XP · هر ۱۵ دعوت: Premium Silver",
                style=MaterialTheme.typography.bodySmall)
            TextButton(onClick={
                busy=true
                scope.launch {
                    runCatching {
                        client.refreshEntitlement()
                        client.progress()
                    }.onSuccess {
                        progress=it
                        runCatching { client.achievementStatus() }
                            .onSuccess { result -> achievements = result }
                        message="وضعیت حساب، مجوز و نشان‌ها به‌روزرسانی شد."
                    }
                        .onFailure { message="ارتباط با سرور حساب یا لایسنس ناموفق بود." }
                    busy=false
                }
            },enabled=!busy) { Text("به‌روزرسانی حساب و مجوز") }
            TextButton(onClick={client.signOut();loggedIn=false;progress=null;achievements=null;message=""}) {
                Text("خروج از حساب")
            }
        }
        if(message.isNotBlank()) Text(message,style=MaterialTheme.typography.bodySmall)
    }
}
