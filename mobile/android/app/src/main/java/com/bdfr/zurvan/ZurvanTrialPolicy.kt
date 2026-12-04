package com.bdfr.zurvan

import android.content.Context
import android.provider.Settings
import java.util.concurrent.TimeUnit
import java.security.MessageDigest

internal object ZurvanTrialPolicy {
    private const val PREFS = "zurvan_license_policy"
    private const val STARTED_AT = "trial_started_at"
    private const val DEVICE_BINDING = "trial_device_binding"
    private const val LAST_SEEN_AT = "trial_last_seen_at"
    private const val CLOCK_ROLLBACK = "trial_clock_rollback"
    private const val TRIAL_DAYS = 45L

    data class Entitlement(
        val canWrite: Boolean,
        val trialActive: Boolean,
        val trialExpired: Boolean,
        val daysRemaining: Int,
        val expiresAtMillis: Long
    )

    fun fingerprint(context: Context): String {
        val id = Settings.Secure.getString(context.contentResolver, Settings.Secure.ANDROID_ID)
            ?.takeIf { it.isNotBlank() } ?: error("Device identity unavailable")
        return MessageDigest.getInstance("SHA-256")
            .digest("zurvan-trial-v1|android|$id".toByteArray(Charsets.UTF_8))
            .joinToString("") { "%02x".format(it) }
    }

    @Synchronized
    fun evaluate(context: Context): Entitlement {
        val app = context.applicationContext
        val prefs = app.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val deviceId = Settings.Secure.getString(app.contentResolver, Settings.Secure.ANDROID_ID)
            ?: "android-device-unavailable"
        val binding = prefs.getString(DEVICE_BINDING, null)
        var started = prefs.getLong(STARTED_AT, 0L)
        if (started <= 0L) {
            started = System.currentTimeMillis()
            prefs.edit().putString(DEVICE_BINDING, deviceId).putLong(STARTED_AT, started).commit()
        } else if (binding != deviceId) {
            // A changed Android installation identifier is not allowed to reset the trial.
            prefs.edit().putString(DEVICE_BINDING, deviceId).commit()
        }
        val now = System.currentTimeMillis()
        val lastSeen = prefs.getLong(LAST_SEEN_AT, 0L)
        val rollbackDetected = prefs.getBoolean(CLOCK_ROLLBACK, false) ||
            (lastSeen > 0L && now + TimeUnit.MINUTES.toMillis(5) < lastSeen)
        val editor = prefs.edit().putLong(LAST_SEEN_AT, maxOf(now, lastSeen))
        if (rollbackDetected) editor.putBoolean(CLOCK_ROLLBACK, true)
        editor.commit()
        val expiry = minOf(started + TimeUnit.DAYS.toMillis(TRIAL_DAYS), prefs.getLong("server_trial_expiry", Long.MAX_VALUE))
        val trialActive = prefs.contains("server_trial_expiry") && !rollbackDetected && now < expiry
        val activation = app.getSharedPreferences("zurvan_license", Context.MODE_PRIVATE)
            .getString("activation_code", null)
        val paid = activation != null && ZurvanActivation.validate(app, activation)
        return Entitlement(
            canWrite = paid || trialActive,
            trialActive = trialActive && !paid,
            trialExpired = !paid && !trialActive,
            daysRemaining = if (trialActive) ((expiry - now + TimeUnit.DAYS.toMillis(1) - 1) / TimeUnit.DAYS.toMillis(1)).toInt().coerceAtLeast(1) else 0,
            expiresAtMillis = expiry
        )
    }

    @Synchronized
    fun retainServerExpiry(context: Context, expiresAt: Long) {
        val prefs = context.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        if (expiresAt > 0L) prefs.edit().putLong("server_trial_expiry",
            minOf(expiresAt, prefs.getLong("server_trial_expiry", Long.MAX_VALUE))).commit()
    }

    fun canWrite(context: Context): Boolean {
        val local = evaluate(context)
        return local.canWrite || (ZurvanAccountEntitlement.canWrite &&
            (ZurvanAccountEntitlement.mode != "trial" || local.trialActive))
    }
}