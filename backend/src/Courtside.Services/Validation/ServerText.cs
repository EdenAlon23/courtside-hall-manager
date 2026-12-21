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
    public const string BookingTooFarAhead = "Bookings can be made at most a year ahead.";
    public const string BirthDateInFuture = "Birth date can't be in the future.";
    public const string PointsExceedScore = "Players' points add up to more than the team score.";
    public const string DuplicateMessage = "This message was just sent. Wait a few seconds before sending it again.";
    public const string HalvesInUse = "This court has upcoming half-court bookings. Cancel or move them before turning off half-court booking.";

    public const string PrivacyNotAccepted = "Please confirm you have read the privacy notice.";
    public const string PlayerNoticeRequired = "Confirm the player (or a parent) was told what is stored and why.";
    public const string StillCoaching = "You still coach active teams. Ask the hall admin to assign another coach first.";
    public const string LastAdmin = "You are the only admin. Make someone else an admin before deleting your account.";
    public const string WrongPassword = "Password is incorrect.";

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
        [DemoReadOnly] = "חשבונות הדמו משותפים לכל המבקרים ולכן אי אפשר לשנות אותם.",
        [BookingTooFarAhead] = "אפשר להזמין עד שנה מראש.",
        [BirthDateInFuture] = "תאריך הלידה לא יכול להיות בעתיד.",
        [PointsExceedScore] = "סכום הנקודות של השחקנים גבוה מהתוצאה של הקבוצה.",
        [DuplicateMessage] = "ההודעה הזו נשלחה הרגע. יש להמתין כמה שניות לפני שליחה חוזרת.",
        [HalvesInUse] = "למגרש יש הזמנות עתידיות של חצי מגרש. יש לבטל או להזיז אותן לפני ביטול האפשרות.",
        [PrivacyNotAccepted] = "יש לאשר שקראת את הודעת הפרטיות.",
        [PlayerNoticeRequired] = "יש לאשר שהשחקן (או ההורה) יודע אילו פרטים נשמרים ולמה.",
        [StillCoaching] = "את/ה עדיין מאמן/ת קבוצות פעילות. יש לבקש ממנהל האולם להעביר אותן למאמן אחר קודם.",
        [LastAdmin] = "את/ה המנהל/ת היחיד/ה. יש למנות מנהל נוסף לפני מחיקת החשבון.",
        [WrongPassword] = "הסיסמה שגויה.",
        ["court"] = "מגרש",
        ["date"] = "תאריך",
        ["start time"] = "שעת התחלה",
        ["duration"] = "משך",
    };

    /// <summary>The message in the current UI culture: Hebrew for "he", the English source otherwise.</summary>
    /// <summary>True when the request asked for Hebrew (the default when no Accept-Language is sent).</summary>
    public static bool IsHebrew => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "he";

    public static string Localize(string english) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "he" && Hebrew.TryGetValue(english, out var hebrew) ? hebrew : english;
}
