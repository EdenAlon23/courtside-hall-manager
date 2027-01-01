using System.Globalization;

namespace Courtside.Services.Validation;

/// <summary>
/// Hebrew versions of the API's own validation messages. English is the source text (as in the code), and the request's
/// culture, set from Accept-Language by the request-localization middleware, picks the language. FluentValidation's
/// built-in messages ("must not be empty", lengths) already ship in Hebrew and follow the same culture.
/// </summary>
public static class ServerText
{
    public const string DemoReadOnly = "Demo accounts are shared and cannot be changed.";
    public const string DemoOthersBooking = "The demo account can't change bookings made by other people.";
    public const string DemoOthersPlayer = "The demo account can't change the details of players that other people added.";

    /// <summary>Shown to the demo accounts instead of a real person's name.</summary>
    public const string Guest = "Guest";
    public const string BookingTooFarAhead = "Bookings can be made at most a year ahead.";
    public const string BirthDateInFuture = "Birth date can't be in the future.";
    public const string PointsExceedScore = "Players' points add up to more than the team score.";
    public const string DuplicateMessage = "This message was just sent. Wait a few seconds before sending it again.";
    public const string HalvesInUse = "This court has upcoming half-court bookings. Cancel or move them before turning off half-court booking.";

    public const string MoveTooLate = "Too close to the start to move this booking. Ask the hall manager.";

    public const string TooManyUpcomingBookings = "You already have 5 upcoming bookings. Cancel one, or wait until one has passed.";

    public const string BookingChanged = "This booking changed since you opened it. Check it again.";
    public const string RejectHasPayments = "This booking has payments. Approve it, or move it to another time.";
    public const string EventTimeChanged = "The time of this event has changed. Check the new time and answer again.";

    public const string EventCancelled = "This event was cancelled and cannot be changed.";
    public const string DuplicateEvent = "The team already has this event at this time.";
    public const string DuplicateGame = "This game is already recorded.";
    public const string ReportRange = "The end date can't be before the start date, and the range can cover at most {0} days.";

    public const string DateOutOfRange = "Date is out of range.";
    public const string PlayerAlreadyOnTeam = "A player with this name and phone is already on the team.";

    public const string EmailNotAllowed = "This e-mail address can't be used to sign up.";
    public const string PrivacyNotAccepted = "Please confirm you have read the privacy notice.";
    public const string PlayerNoticeRequired = "Confirm the player (or a parent) was told what is stored and why.";
    public const string StillCoaching = "You still coach active teams. Ask the hall admin to assign another coach first.";
    public const string UserStillCoaching = "This user still coaches active teams. Assign another coach to those teams first.";
    public const string TeamNeedsCoach = "This team's coach can no longer coach. Choose another coach before activating the team.";
    public const string LastAdmin = "You are the only admin. Make someone else an admin before deleting your account.";
    public const string LastActiveAdmin = "This is the only active hall admin. Make someone else an admin first.";
    public const string WrongPassword = "Password is incorrect.";

    public const string AccountMustBePlayer = "The account must be a Player to connect a card.";
    public const string CardAlreadyConnected = "This card is already connected to another account.";
    public const string AccountAlreadyConnected = "This account is already connected to another card.";

    public const string RosterImportFileRequired = "A CSV file is required.";
    public const string RosterImportFileTooLarge = "The file must be 64 KB or smaller.";
    public const string RosterImportFileNotUtf8 = "The file must be UTF-8 text.";
    public const string RosterImportNoRows = "The file must have at least one player row.";
    public const string RosterImportTooManyRows = "A file can have at most 100 player rows.";
    public const string RosterImportFullNameColumnMissing = "The column for full name is missing, or appears more than once.";
    public const string RosterImportPhoneColumnMissing = "The column for phone is missing, or appears more than once.";
    public const string RosterImportBirthDateFormat = "Birth date must be dd/MM/yyyy or yyyy-MM-dd.";
    public const string RosterImportJerseyNotANumber = "Jersey number must be a whole number.";
    public const string RosterImportJerseyDuplicate = "This jersey number is already taken by the team or an earlier row in the file.";
    public const string RosterImportNameDuplicate = "This name and phone already exist on the team or earlier in the file.";

    internal static readonly IReadOnlyDictionary<string, string> Hebrew = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Choose at least one channel."] = "יש לבחור לפחות ערוץ אחד.",
        ["Choose a team or players."] = "יש לבחור קבוצה או שחקנים.",
        ["At most 200 recipients."] = "עד 200 נמענים.",
        ["Closing time must be after opening time."] = "שעת הסגירה חייבת להיות אחרי שעת הפתיחה.",
        ["Slot must be 15, 30 or 60 minutes."] = "יחידת הזמן חייבת להיות 15, 30 או 60 דקות.",
        ["Minimum booking must be a multiple of the slot length."] = "ההזמנה המינימלית חייבת להיות כפולה של יחידת הזמן.",
        ["Peak end must be after peak start."] = "סוף שעות השיא חייב להיות אחרי ההתחלה.",
        ["Peak rate must be at least the regular rate."] = "תעריף השיא חייב להיות לפחות כמו התעריף הרגיל.",
        ["Password is too common."] = "הסיסמה נפוצה מדי.",
        ["Phone must be a valid Israeli number."] = "מספר הטלפון חייב להיות מספר ישראלי תקין.",
        ["The new password must be different from the current one."] = "הסיסמה החדשה חייבת להיות שונה מהנוכחית.",
        ["End date must be on or after the start date."] = "תאריך הסיום חייב להיות באותו יום או אחרי תאריך ההתחלה.",
        ["A series can span at most 26 weeks."] = "סדרה יכולה להימשך עד 26 שבועות.",
        ["Enter a valid Israeli phone number."] = "נא להזין מספר טלפון ישראלי תקין.",
        ["Color must be #RRGGBB."] = "הצבע חייב להיות בפורמט ‎#RRGGBB.",
        ["The game date can't be in the future."] = "תאריך המשחק לא יכול להיות בעתיד.",
        ["Every player must be on the team's roster."] = "כל השחקנים חייבים להיות בסגל הקבוצה.",
        ["At most 25 players per game."] = "עד 25 שחקנים למשחק.",
        ["Each player can appear once per game."] = "כל שחקן יכול להופיע פעם אחת במשחק.",
        ["Made shots can't exceed attempts."] = "מספר הקליעות לא יכול לעלות על מספר הניסיונות.",
        ["Three-pointers are part of the field goals."] = "שלשות נספרות גם בזריקות מהשדה.",
        ["Points don't match the made shots."] = "הנקודות לא תואמות לקליעות.",
        ["Minimum booking length is {0} minutes."] = "הזמנה היא לפחות {0} דקות.",
        ["Maximum booking length is {0} minutes."] = "הזמנה היא לכל היותר {0} דקות.",
        ["Length must be a multiple of {0} minutes."] = "משך ההזמנה חייב להיות כפולה של {0} דקות.",
        ["Start time must be on the {0}-minute grid within opening hours."] = "שעת ההתחלה חייבת להיות בשעות הפתיחה ובקפיצות של {0} דקות.",
        ["The booking must end by closing time ({0:HH\\:mm})."] = "ההזמנה חייבת להסתיים עד שעת הסגירה ({0:HH\\:mm}).",
        ["This local time does not exist (daylight-saving change)."] = "השעה הזו לא קיימת בגלל המעבר לשעון קיץ.",
        ["This local time does not exist."] = "השעה הזו לא קיימת בגלל המעבר לשעון קיץ.",
        ["Court not found or inactive."] = "המגרש לא נמצא או לא פעיל.",
        ["Team not found or not yours."] = "הקבוצה לא נמצאה או שאינה שלך.",
        ["This court can only be booked as a whole."] = "את המגרש הזה אפשר להזמין רק בשלמותו.",
        ["Bookings cannot start in the past."] = "אי אפשר להזמין לשעה שכבר עברה.",
        [DemoReadOnly] = "חשבונות הדמו משותפים לכל המבקרים ולכן אי אפשר לשנות אותם.",
        [DemoOthersBooking] = "חשבון הדמו לא יכול לשנות הזמנות של אנשים אחרים.",
        [DemoOthersPlayer] = "חשבון הדמו לא יכול לשנות פרטים של שחקנים שאנשים אחרים הוסיפו.",
        [Guest] = "אורח",
        [BookingTooFarAhead] = "אפשר להזמין עד שנה מראש.",
        [BirthDateInFuture] = "תאריך הלידה לא יכול להיות בעתיד.",
        [PointsExceedScore] = "סכום הנקודות של השחקנים גבוה מהתוצאה של הקבוצה.",
        [DuplicateMessage] = "ההודעה הזו נשלחה הרגע. יש להמתין כמה שניות לפני שליחה חוזרת.",
        [HalvesInUse] = "למגרש יש הזמנות עתידיות של חצי מגרש. יש לבטל או להזיז אותן לפני ביטול האפשרות.",
        [MoveTooLate] = "קרוב מדי לתחילת ההזמנה בשביל להזיז אותה. אפשר לפנות למנהל האולם.",
        ["'to' must be after 'from' and the range can be at most {0} days."] = "תאריך הסיום חייב להיות אחרי תאריך ההתחלה, והטווח יכול להיות עד {0} ימים.",
        ["Amount exceeds the outstanding balance ({0:0.00})."] = "הסכום גבוה מהיתרה לתשלום ({0:0.00}).",
        [TooManyUpcomingBookings] = "כבר יש לך 5 הזמנות עתידיות. אפשר לבטל אחת מהן, או לחכות שאחת תעבור.",
        [BookingChanged] = "ההזמנה השתנתה מאז שפתחת אותה. יש לבדוק אותה שוב.",
        [RejectHasPayments] = "להזמנה הזו יש תשלומים. אפשר לאשר אותה או להעביר אותה למועד אחר.",
        [EventTimeChanged] = "מועד האירוע השתנה. יש לבדוק את המועד החדש ולענות שוב.",
        [EventCancelled] = "האירוע בוטל ואי אפשר לשנות אותו.",
        [DuplicateEvent] = "לקבוצה כבר יש אירוע כזה באותה שעה.",
        [DuplicateGame] = "המשחק הזה כבר נרשם.",
        [ReportRange] = "תאריך הסיום לא יכול להיות לפני תאריך ההתחלה, והטווח יכול לכלול עד {0} ימים.",
        ["Range must be positive and at most {0} days."] = "הטווח חייב להיות חיובי, ועד {0} ימים.",
        ["The range must be 0-{0} days."] = "הטווח חייב להיות בין 0 ל-{0} ימים.",
        // Fixed 400 texts. The exception handler translates them.
        ["There is no one to send to."] = "אין למי לשלוח.",
        ["Some players are not on this team."] = "חלק מהשחקנים לא נמצאים בקבוצה הזו.",
        ["Unknown RSVP status."] = "תשובה לא מוכרת.",
        ["Events cannot start in the past."] = "אירוע לא יכול להתחיל בשעה שכבר עברה.",
        ["Current password is incorrect."] = "הסיסמה הנוכחית שגויה.",
        ["courtId is required."] = "יש לבחור מגרש.",
        ["The selected range does not contain this day of the week."] = "היום הזה בשבוע לא נמצא בטווח התאריכים שנבחר.",
        ["Unknown role."] = "תפקיד לא מוכר.",
        ["Jersey number must be 0-99."] = "מספר החולצה חייב להיות בין 0 ל-99.",
        ["The coach must be an active coach or admin."] = "המאמן חייב להיות מאמן או מנהל פעיל.",
        ["The file must be a PNG, JPEG or WebP image."] = "הקובץ חייב להיות תמונה מסוג PNG, JPEG או WebP.",
        ["The image must be 1 MB or smaller."] = "התמונה חייבת להיות עד 1MB.",
        [DateOutOfRange] = "התאריך מחוץ לטווח האפשרי.",
        [PlayerAlreadyOnTeam] = "שחקן עם השם והטלפון האלה כבר נמצא בקבוצה.",
        [EmailNotAllowed] = "אי אפשר להירשם עם כתובת האימייל הזאת.",
        [PrivacyNotAccepted] = "יש לאשר שקראת את הודעת הפרטיות.",
        [PlayerNoticeRequired] = "יש לאשר שהשחקן (או ההורה) יודע אילו פרטים נשמרים ולמה.",
        [StillCoaching] = "את/ה עדיין מאמן/ת קבוצות פעילות. יש לבקש ממנהל האולם להעביר אותן למאמן אחר קודם.",
        [UserStillCoaching] = "המשתמש/ת עדיין מאמן/ת קבוצות פעילות. יש להעביר אותן למאמן אחר קודם.",
        [TeamNeedsCoach] = "מאמן הקבוצה כבר לא יכול לאמן. יש לבחור מאמן אחר לפני הפעלת הקבוצה.",
        [LastAdmin] = "את/ה המנהל/ת היחיד/ה. יש למנות מנהל נוסף לפני מחיקת החשבון.",
        [LastActiveAdmin] = "זה מנהל האולם הפעיל היחיד. יש למנות מנהל נוסף קודם.",
        [WrongPassword] = "הסיסמה שגויה.",
        [AccountMustBePlayer] = "החשבון חייב להיות מסוג שחקן כדי לחבר כרטיס.",
        [CardAlreadyConnected] = "הכרטיס הזה כבר מחובר לחשבון אחר.",
        [AccountAlreadyConnected] = "החשבון הזה כבר מחובר לכרטיס אחר.",
        [RosterImportFileRequired] = "יש להעלות קובץ CSV.",
        [RosterImportFileTooLarge] = "הקובץ חייב להיות עד 64KB.",
        [RosterImportFileNotUtf8] = "הקובץ חייב להיות בקידוד UTF-8.",
        [RosterImportNoRows] = "בקובץ חייבת להיות לפחות שורת שחקן אחת.",
        [RosterImportTooManyRows] = "בקובץ יכולות להיות עד 100 שורות שחקנים.",
        [RosterImportFullNameColumnMissing] = "עמודת השם המלא חסרה, או מופיעה יותר מפעם אחת.",
        [RosterImportPhoneColumnMissing] = "עמודת הטלפון חסרה, או מופיעה יותר מפעם אחת.",
        [RosterImportBirthDateFormat] = "תאריך הלידה חייב להיות בפורמט dd/MM/yyyy או yyyy-MM-dd.",
        [RosterImportJerseyNotANumber] = "מספר החולצה חייב להיות מספר שלם.",
        [RosterImportJerseyDuplicate] = "מספר החולצה הזה כבר תפוס על ידי הקבוצה או שורה קודמת בקובץ.",
        [RosterImportNameDuplicate] = "השם והטלפון האלה כבר קיימים בקבוצה או בשורה קודמת בקובץ.",
        // Conflicts (409). The exception handler translates them, because the Data layer raises some of them too.
        ["You cannot deactivate your own account."] = "אי אפשר להשבית את החשבון של עצמך.",
        ["You cannot change your own role."] = "אי אפשר לשנות את התפקיד של עצמך.",
        ["This event has already started or was cancelled."] = "האירוע כבר התחיל או בוטל.",
        ["This jersey number is already taken in the team."] = "מספר החולצה הזה כבר תפוס בקבוצה.",
        ["None of the dates in this series are available."] = "אף תאריך בסדרה הזו לא פנוי.",
        ["This court is not active."] = "המגרש הזה לא פעיל.",
        ["This booking is already cancelled or completed."] = "ההזמנה כבר בוטלה או הסתיימה.",
        ["A booking that has started can only be cancelled by the hall manager."] = "הזמנה שכבר התחילה יכולה להתבטל רק על ידי מנהל האולם.",
        ["Only pending bookings can be approved or rejected."] = "אפשר לאשר או לדחות רק הזמנות שממתינות לאישור.",
        ["Cancelled or completed bookings cannot be changed."] = "אי אפשר לשנות הזמנה שבוטלה או הסתיימה.",
        ["A booking that has started cannot be moved."] = "אי אפשר להזיז הזמנה שכבר התחילה.",
        ["This booking was cancelled in time and has nothing to pay."] = "ההזמנה בוטלה בזמן, ואין עליה תשלום.",
        ["Approve this booking before recording a payment."] = "יש לאשר את ההזמנה לפני רישום תשלום.",
        ["An account with this e-mail already exists."] = "כבר קיים חשבון עם המייל הזה.",
        ["A team with this name already exists."] = "כבר קיימת קבוצה עם השם הזה.",
        ["This court has bookings. Deactivate it instead of deleting it."] = "למגרש יש הזמנות. אפשר להשבית אותו במקום למחוק.",
        ["The player is already on this team."] = "השחקן כבר נמצא בקבוצה הזו.",
        ["A court with this name already exists."] = "כבר קיים מגרש עם השם הזה.",
        ["This item already exists."] = "הפריט הזה כבר קיים.",
        ["The court is already booked at the selected time."] = "המגרש כבר תפוס בשעה שנבחרה.",
        ["The booking was changed by someone else. Reload and try again."] = "מישהו אחר שינה את ההזמנה. יש לרענן ולנסות שוב.",
        ["court"] = "מגרש",
        ["date"] = "תאריך",
        ["start time"] = "שעת התחלה",
        ["duration"] = "משך",
    };

    /// <summary>True when the request asked for Hebrew (the default when no Accept-Language is sent).</summary>
    public static bool IsHebrew => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "he";

    /// <summary>The message in the current UI culture: Hebrew for "he", the English source otherwise.</summary>
    public static string Localize(string english) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "he" && Hebrew.TryGetValue(english, out var hebrew) ? hebrew : english;

    /// <summary>Same, for a message with values: the template ("... {0} minutes.") is what gets translated.</summary>
    public static string Localize(string englishTemplate, params ReadOnlySpan<object?> values) =>
        string.Format(CultureInfo.InvariantCulture, Localize(englishTemplate), values);
}
