namespace NetWasm.UI.BareComponents;

/// <summary>
/// The message keys of the library's default (English) texts: the public dictionary
/// contract between <see cref="I18nProvider"/> overrides and the components. A
/// <see cref="I18nProvider.Messages"/> dictionary maps these keys to translations;
/// templates may contain <c>{0}</c> and <c>{1}</c> placeholders, substituted by
/// <see cref="I18n.Translate(string, string, string)"/> /
/// <see cref="I18n.Translate(string, string, string, string)"/> with plain ASCII
/// replacement (no culture tables, no ICU). Keys with no dictionary entry fall back to
/// the English default the component passes alongside the key, so a partial dictionary
/// (only the keys you translate) is the normal case. Grouped by component.
/// </summary>
public static class I18nKeys
{
    // Calendar

    /// <summary><c>calendar.previousMonth</c> — the paging-back button's <c>aria-label</c> (default <c>"Previous month"</c>).</summary>
    public const string CalendarPreviousMonth = "calendar.previousMonth";

    /// <summary><c>calendar.nextMonth</c> — the paging-forward button's <c>aria-label</c> (default <c>"Next month"</c>).</summary>
    public const string CalendarNextMonth = "calendar.nextMonth";

    /// <summary><c>calendar.previous</c> — the paging-back button's default visible content (default <c>"Previous"</c>).</summary>
    public const string CalendarPrevious = "calendar.previous";

    /// <summary><c>calendar.next</c> — the paging-forward button's default visible content (default <c>"Next"</c>).</summary>
    public const string CalendarNext = "calendar.next";

    /// <summary><c>calendar.month.1</c> — January's name (default <c>"January"</c>).</summary>
    public const string CalendarMonth1 = "calendar.month.1";

    /// <summary><c>calendar.month.2</c> — February's name (default <c>"February"</c>).</summary>
    public const string CalendarMonth2 = "calendar.month.2";

    /// <summary><c>calendar.month.3</c> — March's name (default <c>"March"</c>).</summary>
    public const string CalendarMonth3 = "calendar.month.3";

    /// <summary><c>calendar.month.4</c> — April's name (default <c>"April"</c>).</summary>
    public const string CalendarMonth4 = "calendar.month.4";

    /// <summary><c>calendar.month.5</c> — May's name (default <c>"May"</c>).</summary>
    public const string CalendarMonth5 = "calendar.month.5";

    /// <summary><c>calendar.month.6</c> — June's name (default <c>"June"</c>).</summary>
    public const string CalendarMonth6 = "calendar.month.6";

    /// <summary><c>calendar.month.7</c> — July's name (default <c>"July"</c>).</summary>
    public const string CalendarMonth7 = "calendar.month.7";

    /// <summary><c>calendar.month.8</c> — August's name (default <c>"August"</c>).</summary>
    public const string CalendarMonth8 = "calendar.month.8";

    /// <summary><c>calendar.month.9</c> — September's name (default <c>"September"</c>).</summary>
    public const string CalendarMonth9 = "calendar.month.9";

    /// <summary><c>calendar.month.10</c> — October's name (default <c>"October"</c>).</summary>
    public const string CalendarMonth10 = "calendar.month.10";

    /// <summary><c>calendar.month.11</c> — November's name (default <c>"November"</c>).</summary>
    public const string CalendarMonth11 = "calendar.month.11";

    /// <summary><c>calendar.month.12</c> — December's name (default <c>"December"</c>).</summary>
    public const string CalendarMonth12 = "calendar.month.12";

    /// <summary><c>calendar.weekday.0</c> — Sunday's short name in the grid header (default <c>"Sun"</c>).</summary>
    public const string CalendarWeekday0 = "calendar.weekday.0";

    /// <summary><c>calendar.weekday.1</c> — Monday's short name in the grid header (default <c>"Mon"</c>).</summary>
    public const string CalendarWeekday1 = "calendar.weekday.1";

    /// <summary><c>calendar.weekday.2</c> — Tuesday's short name in the grid header (default <c>"Tue"</c>).</summary>
    public const string CalendarWeekday2 = "calendar.weekday.2";

    /// <summary><c>calendar.weekday.3</c> — Wednesday's short name in the grid header (default <c>"Wed"</c>).</summary>
    public const string CalendarWeekday3 = "calendar.weekday.3";

    /// <summary><c>calendar.weekday.4</c> — Thursday's short name in the grid header (default <c>"Thu"</c>).</summary>
    public const string CalendarWeekday4 = "calendar.weekday.4";

    /// <summary><c>calendar.weekday.5</c> — Friday's short name in the grid header (default <c>"Fri"</c>).</summary>
    public const string CalendarWeekday5 = "calendar.weekday.5";

    /// <summary><c>calendar.weekday.6</c> — Saturday's short name in the grid header (default <c>"Sat"</c>).</summary>
    public const string CalendarWeekday6 = "calendar.weekday.6";

    /// <summary><c>calendar.weekdayLong.0</c> — Sunday's full name in day labels and <c>abbr</c> (default <c>"Sunday"</c>).</summary>
    public const string CalendarWeekdayLong0 = "calendar.weekdayLong.0";

    /// <summary><c>calendar.weekdayLong.1</c> — Monday's full name in day labels and <c>abbr</c> (default <c>"Monday"</c>).</summary>
    public const string CalendarWeekdayLong1 = "calendar.weekdayLong.1";

    /// <summary><c>calendar.weekdayLong.2</c> — Tuesday's full name in day labels and <c>abbr</c> (default <c>"Tuesday"</c>).</summary>
    public const string CalendarWeekdayLong2 = "calendar.weekdayLong.2";

    /// <summary><c>calendar.weekdayLong.3</c> — Wednesday's full name in day labels and <c>abbr</c> (default <c>"Wednesday"</c>).</summary>
    public const string CalendarWeekdayLong3 = "calendar.weekdayLong.3";

    /// <summary><c>calendar.weekdayLong.4</c> — Thursday's full name in day labels and <c>abbr</c> (default <c>"Thursday"</c>).</summary>
    public const string CalendarWeekdayLong4 = "calendar.weekdayLong.4";

    /// <summary><c>calendar.weekdayLong.5</c> — Friday's full name in day labels and <c>abbr</c> (default <c>"Friday"</c>).</summary>
    public const string CalendarWeekdayLong5 = "calendar.weekdayLong.5";

    /// <summary><c>calendar.weekdayLong.6</c> — Saturday's full name in day labels and <c>abbr</c> (default <c>"Saturday"</c>).</summary>
    public const string CalendarWeekdayLong6 = "calendar.weekdayLong.6";

    /// <summary><c>calendar.monthYear</c> — the month/year heading template: <c>{0}</c> month name, <c>{1}</c> year (default <c>"{0} {1}"</c>).</summary>
    public const string CalendarMonthYear = "calendar.monthYear";

    /// <summary><c>calendar.dateRange</c> — the visible-range template for several months: <c>{0}</c> first month/year, <c>{1}</c> last month/year (default <c>"{0} to {1}"</c>).</summary>
    public const string CalendarDateRange = "calendar.dateRange";

    /// <summary><c>calendar.dayLabel</c> — one day's accessible-label template: <c>{0}</c> weekday, <c>{1}</c> month, <c>{2}</c> day of month, <c>{3}</c> year (default <c>"{0}, {1} {2}, {3}"</c>).</summary>
    public const string CalendarDayLabel = "calendar.dayLabel";

    /// <summary><c>calendar.today</c> — the today prefix template applied to a day label: <c>{0}</c> the day label (default <c>"Today, {0}"</c>).</summary>
    public const string CalendarToday = "calendar.today";

    /// <summary><c>calendar.selected</c> — the selected suffix template applied to a day label: <c>{0}</c> the day label (default <c>"{0} selected"</c>).</summary>
    public const string CalendarSelected = "calendar.selected";

    /// <summary><c>calendar.firstAvailableDate</c> — the min-bound suffix template applied to a day label: <c>{0}</c> the day label (default <c>"{0}, First available date"</c>).</summary>
    public const string CalendarFirstAvailableDate = "calendar.firstAvailableDate";

    /// <summary><c>calendar.lastAvailableDate</c> — the max-bound suffix template applied to a day label: <c>{0}</c> the day label (default <c>"{0}, Last available date"</c>).</summary>
    public const string CalendarLastAvailableDate = "calendar.lastAvailableDate";

    /// <summary>
    /// The month-name key for a 1-based month (<c>calendar.month.1</c>..<c>calendar.month.12</c>);
    /// out-of-range months wrap modulo 12.
    /// </summary>
    /// <param name="month">The month, 1 = January.</param>
    /// <returns>The key constant for that month.</returns>
    public static string CalendarMonthKey(int month)
    {
        var normalized = (month - 1) % 12;
        if (normalized < 0) normalized += 12;
        switch (normalized + 1)
        {
            case 1: return CalendarMonth1;
            case 2: return CalendarMonth2;
            case 3: return CalendarMonth3;
            case 4: return CalendarMonth4;
            case 5: return CalendarMonth5;
            case 6: return CalendarMonth6;
            case 7: return CalendarMonth7;
            case 8: return CalendarMonth8;
            case 9: return CalendarMonth9;
            case 10: return CalendarMonth10;
            case 11: return CalendarMonth11;
            default: return CalendarMonth12;
        }
    }

    /// <summary>
    /// The short-weekday-name key for a day of the week (<c>calendar.weekday.0</c>..<c>calendar.weekday.6</c>,
    /// 0 = Sunday); out-of-range values wrap modulo 7.
    /// </summary>
    /// <param name="dayOfWeek">The day of the week, 0 = Sunday.</param>
    /// <returns>The key constant for that weekday.</returns>
    public static string CalendarWeekdayKey(int dayOfWeek) => CalendarWeekdayAt(NormalizeDayOfWeek(dayOfWeek), long_: false);

    /// <summary>
    /// The full-weekday-name key for a day of the week (<c>calendar.weekdayLong.0</c>..<c>calendar.weekdayLong.6</c>,
    /// 0 = Sunday); out-of-range values wrap modulo 7.
    /// </summary>
    /// <param name="dayOfWeek">The day of the week, 0 = Sunday.</param>
    /// <returns>The key constant for that weekday.</returns>
    public static string CalendarWeekdayLongKey(int dayOfWeek) => CalendarWeekdayAt(NormalizeDayOfWeek(dayOfWeek), long_: true);

    private static int NormalizeDayOfWeek(int dayOfWeek)
    {
        var normalized = dayOfWeek % 7;
        return normalized < 0 ? normalized + 7 : normalized;
    }

    private static string CalendarWeekdayAt(int dayOfWeek, bool long_)
    {
        if (long_)
        {
            switch (dayOfWeek)
            {
                case 0: return CalendarWeekdayLong0;
                case 1: return CalendarWeekdayLong1;
                case 2: return CalendarWeekdayLong2;
                case 3: return CalendarWeekdayLong3;
                case 4: return CalendarWeekdayLong4;
                case 5: return CalendarWeekdayLong5;
                default: return CalendarWeekdayLong6;
            }
        }

        switch (dayOfWeek)
        {
            case 0: return CalendarWeekday0;
            case 1: return CalendarWeekday1;
            case 2: return CalendarWeekday2;
            case 3: return CalendarWeekday3;
            case 4: return CalendarWeekday4;
            case 5: return CalendarWeekday5;
            default: return CalendarWeekday6;
        }
    }

    // PasswordInput

    /// <summary><c>password.show</c> — the visibility toggle's accessible name while hidden (default <c>"Show password"</c>).</summary>
    public const string PasswordShow = "password.show";

    /// <summary><c>password.hide</c> — the visibility toggle's accessible name while shown (default <c>"Hide password"</c>).</summary>
    public const string PasswordHide = "password.hide";

    // Search

    /// <summary><c>search.clear</c> — the clear button's accessible name (default <c>"Clear search"</c>).</summary>
    public const string SearchClear = "search.clear";

    // Rating

    /// <summary><c>rating.star</c> — a 1-star item's label template: <c>{0}</c> the value (default <c>"{0} star"</c>).</summary>
    public const string RatingStar = "rating.star";

    /// <summary><c>rating.stars</c> — an item's label template for values other than 1: <c>{0}</c> the value (default <c>"{0} stars"</c>).</summary>
    public const string RatingStars = "rating.stars";

    /// <summary><c>rating.label</c> — the rating radiogroup's default accessible name (default <c>"Rating"</c>).</summary>
    public const string RatingLabel = "rating.label";

    // SegmentedControl

    /// <summary><c>segmentedControl.label</c> — the segmented control radiogroup's default accessible name (default <c>"Options"</c>).</summary>
    public const string SegmentedControlLabel = "segmentedControl.label";

    // OTPField

    /// <summary><c>otp.digit</c> — one code slot's label template: <c>{0}</c> the 1-based slot index, <c>{1}</c> the total number of slots (default <c>"Digit {0} of {1}"</c>).</summary>
    public const string OtpDigit = "otp.digit";

    // NumberField

    /// <summary><c>numberField.increase</c> — the increment spin button's accessible name (default <c>"Increase"</c>).</summary>
    public const string NumberFieldIncrease = "numberField.increase";

    /// <summary><c>numberField.decrease</c> — the decrement spin button's accessible name (default <c>"Decrease"</c>).</summary>
    public const string NumberFieldDecrease = "numberField.decrease";

    // Toast

    /// <summary><c>toast.close</c> — a toast's close button accessible name (default <c>"Close"</c>).</summary>
    public const string ToastClose = "toast.close";

    /// <summary><c>toast.notifications</c> — the toast region's accessible name (default <c>"Notifications"</c>).</summary>
    public const string ToastNotifications = "toast.notifications";

    // Pagination

    /// <summary><c>pagination.label</c> — the pagination navigation's accessible name (default <c>"Pagination"</c>).</summary>
    public const string PaginationLabel = "pagination.label";

    /// <summary><c>pagination.morePages</c> — the visually hidden text of an ellipsis (default <c>"More pages"</c>).</summary>
    public const string PaginationMorePages = "pagination.morePages";

    /// <summary><c>pagination.previous</c> — the previous-page button's default content (default <c>"Previous"</c>).</summary>
    public const string PaginationPrevious = "pagination.previous";

    /// <summary><c>pagination.next</c> — the next-page button's default content (default <c>"Next"</c>).</summary>
    public const string PaginationNext = "pagination.next";

    /// <summary><c>pagination.first</c> — the first-page button's default content (default <c>"First"</c>).</summary>
    public const string PaginationFirst = "pagination.first";

    /// <summary><c>pagination.last</c> — the last-page button's default content (default <c>"Last"</c>).</summary>
    public const string PaginationLast = "pagination.last";

    // Breadcrumbs

    /// <summary><c>breadcrumbs.label</c> — the breadcrumb navigation's accessible name (default <c>"Breadcrumbs"</c>).</summary>
    public const string BreadcrumbsLabel = "breadcrumbs.label";

    // FileField

    /// <summary><c>fileField.chooseFiles</c> — the picker trigger button's default content (default <c>"Choose files"</c>).</summary>
    public const string FileFieldChooseFiles = "fileField.chooseFiles";

    /// <summary><c>fileField.dropFiles</c> — the drop zone's default content (default <c>"Drop files here"</c>).</summary>
    public const string FileFieldDropFiles = "fileField.dropFiles";

    /// <summary><c>fileField.clearFiles</c> — the clear button's accessible name (default <c>"Clear files"</c>).</summary>
    public const string FileFieldClearFiles = "fileField.clearFiles";

    /// <summary><c>fileField.clear</c> — the clear button's default content (default <c>"Clear"</c>).</summary>
    public const string FileFieldClear = "fileField.clear";

    // Steps

    /// <summary><c>steps.previous</c> — the previous-step button's default content (default <c>"Previous"</c>).</summary>
    public const string StepsPrevious = "steps.previous";

    /// <summary><c>steps.next</c> — the next-step button's default content (default <c>"Next"</c>).</summary>
    public const string StepsNext = "steps.next";

    // DatePicker

    /// <summary><c>datePicker.chooseDate</c> — the trigger button's accessible name (default <c>"Choose date"</c>).</summary>
    public const string DatePickerChooseDate = "datePicker.chooseDate";

    /// <summary><c>datePicker.pickDate</c> — the value display's placeholder while no date is selected (default <c>"Pick a date"</c>).</summary>
    public const string DatePickerPickDate = "datePicker.pickDate";

    // ColorPicker / ColorWheel

    /// <summary><c>colorPicker.chooseColor</c> — the trigger button's accessible name (default <c>"Choose color"</c>).</summary>
    public const string ColorPickerChooseColor = "colorPicker.chooseColor";

    /// <summary><c>colorWheel.hue</c> — the hue thumb's and hidden input's accessible name (default <c>"Hue"</c>).</summary>
    public const string ColorWheelHue = "colorWheel.hue";

    // NavigationMenu

    /// <summary><c>navigationMenu.label</c> — the navigation menu's accessible name (default <c>"Main"</c>).</summary>
    public const string NavigationMenuLabel = "navigationMenu.label";

    // Resizable

    /// <summary><c>resizable.resize</c> — the resize handle separator's default accessible name (default <c>"Resize panels"</c>).</summary>
    public const string ResizableResize = "resizable.resize";

    // Statistic

    /// <summary><c>statistic.increasedBy</c> — the trend part's visually hidden sentence prefix template: <c>{0}</c> the formatted magnitude (default <c>"increased by {0}"</c>).</summary>
    public const string StatisticIncreasedBy = "statistic.increasedBy";

    /// <summary><c>statistic.decreasedBy</c> — the trend part's visually hidden sentence prefix template: <c>{0}</c> the formatted magnitude (default <c>"decreased by {0}"</c>).</summary>
    public const string StatisticDecreasedBy = "statistic.decreasedBy";

    /// <summary><c>statistic.noChange</c> — the trend part's visually hidden sentence for a zero change (default <c>"no change"</c>).</summary>
    public const string StatisticNoChange = "statistic.noChange";
}
