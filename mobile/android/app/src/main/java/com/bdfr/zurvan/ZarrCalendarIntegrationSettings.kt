package com.bdfr.zurvan

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.CloudSync
import androidx.compose.material.icons.outlined.LinkOff
import androidx.compose.material.icons.outlined.Sync
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import java.text.DateFormat
import java.util.Date

object ZarrCalendarIntegration {
    const val PREFERENCES = "zurvan_zarr_integration"
    const val KEY_API_BASE_URL = "api_base_url"
    const val KEY_LAST_SYNC = "last_sync_at"
    const val KEY_LAST_STATUS = "last_status"
}

@Composable
fun ZarrCalendarIntegrationSettings() {
    val context = LocalContext.current
    val preferences = remember(context) {
        context.getSharedPreferences(
            ZarrCalendarIntegration.PREFERENCES,
            android.content.Context.MODE_PRIVATE
        )
    }
    val secureStore = remember(context) { ZurvanCloudSecureStore(context) }
    val repository = remember(context) { AndroidLocalRepository(context) }

    var baseUrl by remember {
        mutableStateOf(
            preferences.getString(ZarrCalendarIntegration.KEY_API_BASE_URL, "")
                .orEmpty()
        )
    }
    var token by remember { mutableStateOf("") }
    var hasSavedToken by remember {
        mutableStateOf(
            runCatching {
                !secureStore.get(ZurvanCloudSecureStore.ZARR_CALENDAR_TOKEN).isNullOrBlank()
            }.getOrDefault(false)
        )
    }
    var status by remember {
        mutableStateOf(
            preferences.getString(ZarrCalendarIntegration.KEY_LAST_STATUS, "")
                .orEmpty()
        )
    }
    var lastSync by remember {
        mutableStateOf(
            preferences.getLong(ZarrCalendarIntegration.KEY_LAST_SYNC, 0L)
        )
    }
    var message by remember { mutableStateOf("") }
    var showDisconnect by remember { mutableStateOf(false) }

    LaunchedEffect(preferences) {
        while (isActive) {
            status = preferences.getString(
                ZarrCalendarIntegration.KEY_LAST_STATUS,
                ""
            ).orEmpty()
            lastSync = preferences.getLong(
                ZarrCalendarIntegration.KEY_LAST_SYNC,
                0L
            )
            delay(2_000)
        }
    }

    Card(
        modifier = Modifier.fillMaxWidth(),
        colors = CardDefaults.cardColors()
    ) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Row {
                Icon(Icons.Outlined.CloudSync, contentDescription = null)
                Spacer(Modifier.width(8.dp))
                Text("اتصال مستقل به زر")
            }
            Text(
                "زروان اطلاعات مجاز تقویم زر را دریافت می‌کند و یادآوری‌ها را روی همین گوشی زمان‌بندی می‌کند. برای اجرای اعلان‌ها لازم نیست نرم‌افزار دسکتاپ زر باز باشد؛ سرور API زر باید در دسترس بماند."
            )
            OutlinedTextField(
                value = baseUrl,
                onValueChange = { baseUrl = it },
                modifier = Modifier.fillMaxWidth(),
                label = { Text("نشانی سرور API زر") },
                placeholder = { Text("https://zarr.example.com") },
                singleLine = true,
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri)
            )
            OutlinedTextField(
                value = token,
                onValueChange = { token = it },
                modifier = Modifier.fillMaxWidth(),
                label = {
                    Text(
                        if (hasSavedToken) "کلید جدید (برای جایگزینی اختیاری)"
                        else "کلید محرمانه اتصال"
                    )
                },
                placeholder = {
                    Text(if (hasSavedToken) "کلید در فضای امن ذخیره شده است" else "zarr_int_...")
                },
                singleLine = true,
                visualTransformation = PasswordVisualTransformation(),
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password)
            )
            if (hasSavedToken) {
                Text("کلید فعلی در Android Keystore رمزگذاری شده است.")
            }
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                Button(
                    onClick = {
                        val normalizedUrl = baseUrl.trim().trimEnd('/')
                        val localEmulator = normalizedUrl.startsWith("http://10.0.2.2") ||
                            normalizedUrl.startsWith("http://localhost") ||
                            normalizedUrl.startsWith("http://127.0.0.1")
                        if (!normalizedUrl.startsWith("https://") && !localEmulator) {
                            message = "برای اتصال از گوشی به سرور زر، نشانی HTTPS لازم است. HTTP فقط برای localhost و شبیه‌ساز مجاز است."
                        } else if (token.isBlank() && !hasSavedToken) {
                            message = "کلید اتصال زر را وارد کنید."
                        } else {
                            runCatching {
                                if (token.isNotBlank()) {
                                    secureStore.put(
                                        ZurvanCloudSecureStore.ZARR_CALENDAR_TOKEN,
                                        token.trim()
                                    )
                                }
                                preferences.edit()
                                    .putString(
                                        ZarrCalendarIntegration.KEY_API_BASE_URL,
                                        normalizedUrl
                                    )
                                    .apply()
                                baseUrl = normalizedUrl
                                token = ""
                                hasSavedToken = true
                                ZarrCalendarSyncScheduler.ensureScheduled(context)
                                ZarrCalendarSyncScheduler.syncNow(context)
                                message = "اتصال ذخیره شد؛ همگام‌سازی اولیه در صف اجرا قرار گرفت."
                            }.onFailure {
                                message = "ذخیره اتصال انجام نشد: ${it.message}"
                            }
                        }
                    },
                    enabled = baseUrl.isNotBlank()
                ) {
                    Icon(Icons.Outlined.Sync, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text("ذخیره و همگام‌سازی")
                }
                OutlinedButton(
                    onClick = {
                        ZarrCalendarSyncScheduler.syncNow(context)
                        message = "درخواست همگام‌سازی در صف قرار گرفت."
                    },
                    enabled = hasSavedToken && baseUrl.isNotBlank()
                ) {
                    Text("همگام‌سازی اکنون")
                }
            }

            if (status.isNotBlank()) {
                Text(status)
            }
            if (lastSync > 0L) {
                Text(
                    "آخرین بررسی: " + DateFormat.getDateTimeInstance()
                        .format(Date(lastSync))
                )
            }
            if (message.isNotBlank()) {
                Text(message)
            }
            if (hasSavedToken) {
                TextButton(
                    onClick = { showDisconnect = true },
                    enabled = true
                ) {
                    Icon(Icons.Outlined.LinkOff, contentDescription = null)
                    Spacer(Modifier.width(6.dp))
                    Text("قطع اتصال زر")
                }
            }
            Text(
                "مجوز پیشنهادی در زر: رویدادهای تقویم و زمان یادآوری. مبالغ و جزئیات مالی به‌صورت پیش‌فرض لازم نیستند."
            )
        }
    }

    if (showDisconnect) {
        AlertDialog(
            onDismissRequest = { showDisconnect = false },
            title = { Text("قطع اتصال زر") },
            text = {
                Text("کلید ذخیره‌شده حذف می‌شود، همگام‌سازی دوره‌ای متوقف می‌شود و یادآوری‌های واردشده از زر پاک می‌شوند.")
            },
            confirmButton = {
                TextButton(
                    onClick = {
                        showDisconnect = false
                        runCatching {
                            ZarrCalendarSyncScheduler.disconnect(context)
                            secureStore.remove(ZurvanCloudSecureStore.ZARR_CALENDAR_TOKEN)
                            preferences.edit()
                                .remove(ZarrCalendarIntegration.KEY_API_BASE_URL)
                                .remove(ZarrCalendarIntegration.KEY_LAST_STATUS)
                                .remove(ZarrCalendarIntegration.KEY_LAST_SYNC)
                                .apply()
                            repository.reminders.value
                                .filter { it.id.startsWith("zarr_") }
                                .forEach {
                                    AndroidReminderScheduler.cancel(context, it.id)
                                }
                            repository.removeZarrReminders()
                            baseUrl = ""
                            token = ""
                            hasSavedToken = false
                            status = ""
                            lastSync = 0L
                            message = "اتصال زر قطع شد."
                        }.onFailure {
                            message = "قطع اتصال کامل نشد: ${it.message}"
                        }
                    }
                ) { Text("قطع اتصال") }
            },
            dismissButton = {
                TextButton(onClick = { showDisconnect = false }) {
                    Text("انصراف")
                }
            }
        )
    }
}
