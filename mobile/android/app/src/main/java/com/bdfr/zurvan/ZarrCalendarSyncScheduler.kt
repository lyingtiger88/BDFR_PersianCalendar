package com.bdfr.zurvan

import android.content.Context
import androidx.work.Constraints
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import java.util.concurrent.TimeUnit

object ZarrCalendarSyncScheduler {
    private const val PERIODIC_WORK = "zurvan-zarr-calendar-periodic-sync"
    private const val MANUAL_WORK = "zurvan-zarr-calendar-manual-sync"

    fun ensureScheduled(context: Context) {
        val appContext = context.applicationContext
        val preferences = appContext.getSharedPreferences(
            ZarrCalendarIntegration.PREFERENCES,
            Context.MODE_PRIVATE
        )
        val baseUrl = preferences.getString(
            ZarrCalendarIntegration.KEY_API_BASE_URL,
            ""
        ).orEmpty()
        val token = runCatching {
            ZurvanCloudSecureStore(appContext)
                .get(ZurvanCloudSecureStore.ZARR_CALENDAR_TOKEN)
        }.getOrNull()

        if (baseUrl.isBlank() || token.isNullOrBlank()) {
            WorkManager.getInstance(appContext).cancelUniqueWork(PERIODIC_WORK)
            return
        }

        val constraints = Constraints.Builder()
            .setRequiredNetworkType(NetworkType.CONNECTED)
            .build()
        val request = PeriodicWorkRequestBuilder<ZarrCalendarSyncWorker>(
            15,
            TimeUnit.MINUTES
        )
            .setConstraints(constraints)
            .setBackoffCriteria(
                androidx.work.BackoffPolicy.EXPONENTIAL,
                30,
                TimeUnit.SECONDS
            )
            .build()

        WorkManager.getInstance(appContext).enqueueUniquePeriodicWork(
            PERIODIC_WORK,
            ExistingPeriodicWorkPolicy.UPDATE,
            request
        )
    }

    fun syncNow(context: Context) {
        val request = OneTimeWorkRequestBuilder<ZarrCalendarSyncWorker>()
            .setConstraints(
                Constraints.Builder()
                    .setRequiredNetworkType(NetworkType.CONNECTED)
                    .build()
            )
            .setBackoffCriteria(
                androidx.work.BackoffPolicy.EXPONENTIAL,
                20,
                TimeUnit.SECONDS
            )
            .build()

        WorkManager.getInstance(context.applicationContext).enqueueUniqueWork(
            MANUAL_WORK,
            ExistingWorkPolicy.REPLACE,
            request
        )
    }

    fun disconnect(context: Context) {
        WorkManager.getInstance(context.applicationContext)
            .cancelUniqueWork(PERIODIC_WORK)
        WorkManager.getInstance(context.applicationContext)
            .cancelUniqueWork(MANUAL_WORK)
    }
}
