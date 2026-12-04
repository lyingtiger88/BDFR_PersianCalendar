package com.bdfr.zurvan

enum class CalendarPriority(val key: String, val label: String) {
    PERSIAN("persian", "شمسی"),
    HIJRI("hijri", "قمری"),
    GREGORIAN("gregorian", "میلادی")
}

data class LocalPlan(
    val id: String,
    val title: String,
    val dateKey: String,
    val hour: Int,
    val minute: Int,
    val kind: String,
    val isPrivate: Boolean,
    val completed: Boolean = false,
    val icon: String = "📌",
    val deleteAfterDays: Int? = null
)

data class LocalOccasion(
    val id: String,
    val title: String,
    val calendar: CalendarPriority,
    val month: Int,
    val day: Int,
    val hour: Int,
    val minute: Int,
    val annual: Boolean = true,
    val targetPersianYear: Int? = null,
    // Feed identity is distinct from the date system used for matching.
    val sourceCategory: String = calendar.key
)

data class LocalDayNote(
    val dateKey: String,
    val text: String,
    val isPrivate: Boolean
)

data class LocalReminder(
    val id: String,
    val title: String,
    val dateKey: String,
    val hour: Int,
    val minute: Int,
    val isPrivate: Boolean,
    val repeatCount: Int,
    val repeatIntervalMinutes: Int,
    val acknowledged: Boolean = false
)

data class AndroidUiPreferences(
    val calendarOrder: List<CalendarPriority> = listOf(
        CalendarPriority.PERSIAN,
        CalendarPriority.HIJRI,
        CalendarPriority.GREGORIAN
    ),
    val cornerRadius: Float = 18f,
    val railSide: String = "left",
    val hijriDayOffset: Int = 0,
    val showSecondaryCalendar: Boolean = true,
    val showTertiaryCalendar: Boolean = true,
    val dayMediaEnabled: Boolean = false
)


data class OfficialAnnualOccasion(
    val id: String,
    val year: Int,
    val month: Int,
    val day: Int,
    val title: String,
    val isHoliday: Boolean,
    val categories: List<String>
)

data class LocalMediaTag(
    val id: String,
    val uri: String,
    val displayName: String,
    val mimeType: String,
    val tags: List<String>,
    val addedAt: Long,
    val dateKey: String = ""
)
