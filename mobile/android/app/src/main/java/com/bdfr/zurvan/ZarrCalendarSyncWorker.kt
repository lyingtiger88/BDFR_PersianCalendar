package com.bdfr.zurvan

import android.content.Context
import androidx.work.CoroutineWorker
import androidx.work.WorkerParameters
import java.net.HttpURLConnection
import java.net.URL
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.LocalTime
import java.util.Locale
import org.json.JSONObject
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

class ZarrCalendarSyncWorker(
    appContext: Context,
    params: WorkerParameters
) : CoroutineWorker(appContext, params) {

    override suspend fun doWork(): Result = withContext(Dispatchers.IO) {
        val preferences = applicationContext.getSharedPreferences(
            ZarrCalendarIntegration.PREFERENCES,
            Context.MODE_PRIVATE
        )
        val baseUrl = preferences.getString(
            ZarrCalendarIntegration.KEY_API_BASE_URL,
            ""
        )?.trim()?.trimEnd('/').orEmpty()
        val token = runCatching {
            ZurvanCloudSecureStore(applicationContext)
                .get(ZurvanCloudSecureStore.ZARR_CALENDAR_TOKEN)
        }.getOrNull().orEmpty()

        if (baseUrl.isBlank() || token.isBlank()) {
            return@withContext Result.success()
        }

        if (!ZurvanTrialPolicy.canWrite(applicationContext)) {
            saveStatus(preferences, "برای همگام‌سازی یادآورها، اشتراک فعال زروان لازم است.")
            return@withContext Result.success()
        }

        try {
            val from = LocalDate.now().minusDays(7)
            val to = LocalDate.now().plusDays(90)
            val endpoint = "$baseUrl/api/ecosystem/v1/calendar?from=$from&to=$to"
            val connection = (URL(endpoint).openConnection() as HttpURLConnection).apply {
                requestMethod = "GET"
                connectTimeout = 12_000
                readTimeout = 20_000
                setRequestProperty("Accept", "application/json")
                setRequestProperty("Authorization", "Bearer $token")
            }

            val responseCode = connection.responseCode
            if (responseCode == HttpURLConnection.HTTP_UNAUTHORIZED ||
                responseCode == HttpURLConnection.HTTP_FORBIDDEN) {
                saveStatus(
                    preferences,
                    "دسترسی زر معتبر نیست یا مجوز یادآوری فعال نشده است."
                )
                connection.disconnect()
                return@withContext Result.success()
            }
            if (responseCode >= 500) {
                connection.disconnect()
                return@withContext Result.retry()
            }
            if (responseCode != HttpURLConnection.HTTP_OK) {
                connection.disconnect()
                saveStatus(preferences, "پاسخ زر نامعتبر بود: HTTP $responseCode")
                return@withContext Result.failure()
            }

            val payload = connection.inputStream.bufferedReader().use { it.readText() }
            connection.disconnect()
            val items = JSONObject(payload).optJSONArray("items")
            val reminders = buildList {
                if (items != null) {
                    for (index in 0 until items.length()) {
                        val item = items.optJSONObject(index) ?: continue
                        toReminder(item)?.let(::add)
                    }
                }
            }

            val repository = AndroidLocalRepository(applicationContext)
            val oldExternal = repository.reminders.value
                .filter { it.id.startsWith("zarr_") }
            oldExternal.forEach {
                AndroidReminderScheduler.cancel(applicationContext, it.id)
            }

            repository.replaceZarrReminders(reminders)
            reminders.forEach {
                AndroidReminderScheduler.schedule(applicationContext, it)
            }

            saveStatus(
                preferences,
                "همگام‌سازی موفق؛ ${reminders.size} یادآوری از زر دریافت شد."
            )
            Result.success()
        } catch (error: java.io.IOException) {
            saveStatus(preferences, "اتصال به زر برقرار نشد؛ تلاش مجدد انجام می‌شود.")
            Result.retry()
        } catch (error: IllegalStateException) {
            saveStatus(preferences, error.message ?: "ذخیره یادآوری ممکن نشد.")
            Result.success()
        } catch (error: Exception) {
            saveStatus(preferences, "همگام‌سازی انجام نشد: ${error.message ?: "خطای نامشخص"}")
            Result.retry()
        }
    }

    private fun toReminder(item: JSONObject): LocalReminder? {
        val status = item.optString("status", "Open")
        if (status.equals("Completed", ignoreCase = true) ||
            status.equals("Cancelled", ignoreCase = true) ||
            status.equals("Deleted", ignoreCase = true)) {
            return null
        }

        val leadMinutes = item.optInt("reminderMinutesBefore", -1)
        if (leadMinutes < 0) return null

        val externalId = item.optString("id").takeIf { it.isNotBlank() } ?: return null
        val title = item.optString("title", "رویداد زر").trim()
        if (title.isBlank()) return null

        val eventDate = runCatching {
            LocalDate.parse(item.optString("eventDate"))
        }.getOrNull() ?: return null

        val startText = item.optString("startTime", "").take(5)
        val startTime = if (startText.isBlank()) {
            LocalTime.of(9, 0)
        } else {
            runCatching { LocalTime.parse(startText) }
                .getOrElse { LocalTime.of(9, 0) }
        }

        val reminderAt = eventDate
            .atTime(startTime)
            .minusMinutes(leadMinutes.toLong())
        if (!reminderAt.isAfter(LocalDateTime.now())) return null

        val persian = AndroidCalendarEngine.convert(
            CalendarPriority.GREGORIAN,
            reminderAt.year,
            reminderAt.monthValue,
            reminderAt.dayOfMonth
        )
        val dateKey = String.format(
            Locale.US,
            "%04d-%02d-%02d",
            persian.persianYear,
            persian.persianMonth,
            persian.persianDay
        )

        return LocalReminder(
            id = "zarr_${externalId}_$leadMinutes",
            title = "زر · ${title.take(180)}",
            dateKey = dateKey,
            hour = reminderAt.hour,
            minute = reminderAt.minute,
            isPrivate = true,
            repeatCount = 1,
            repeatIntervalMinutes = 5
        )
    }

    private fun saveStatus(
        preferences: android.content.SharedPreferences,
        message: String
    ) {
        preferences.edit()
            .putString(ZarrCalendarIntegration.KEY_LAST_STATUS, message)
            .putLong(
                ZarrCalendarIntegration.KEY_LAST_SYNC,
                System.currentTimeMillis()
            )
            .apply()
    }
}
