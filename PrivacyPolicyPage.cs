namespace OfekTutor;

/// <summary>
/// מדיניות הפרטיות (נדרשת ע"י Google Play, כי האפליקציה אוספת פרטים אישיים ופרטים של ילדים).
/// אם משנים כאן משהו - לעדכן גם את הגרסה שמפורסמת באינטרנט לחנות.
/// </summary>
public class PrivacyPolicyPage : ContentPage
{
    public const string LastUpdated = "01/12/2026";

    private static readonly (string Title, string Body)[] Sections =
    {
        ("מי אנחנו",
         "OfekTutor היא אפליקציה לקביעת שיעורים פרטיים במתמטיקה ובמדעי המחשב אצל אופק (המורה). " +
         "האפליקציה משמשת רק לניהול השיעורים - לא לפרסום ולא למכירת מידע."),

        ("איזה מידע נאסף",
         "• פרטי החשבון: שם, אימייל, טלפון וכתובת.\n" +
         "• פרטי לימוד: כיתה ויחידות לימוד. בחשבון של הורה - השם, הכיתה והיחידות של כל ילד.\n" +
         "• השיעורים: מועדים, נושא, הערות שכתבתם למורה, ומצב התשלום והקבלה (שהמורה מסמן).\n" +
         "• מזהה מכשיר לשליחת התראות (אם אישרתם התראות).\n" +
         "• ההעדפות שלכם: האם לקבל התראות והאם לקבל מיילים."),

        ("למה המידע משמש",
         "• קביעת שיעורים וניהול היומן.\n" +
         "• הכתובת - כדי שהמורה יידע לאן להגיע.\n" +
         "• הטלפון - כדי שהמורה יוכל ליצור קשר.\n" +
         "• תזכורות ועדכונים על שיעורים, בהתראה ובמייל (אפשר לכבות כל אחד מהם בעמוד \"הפרופיל שלי\").\n" +
         "• מעקב של המורה אחרי תשלומים וקבלות."),

        ("מי רואה את המידע",
         "רק אתם והמורה. תלמידים אחרים רואים ביומן רק שהשעה תפוסה, בלי שם או פרטים. " +
         "המידע לא נמכר ולא מועבר לאף אחד לצורכי פרסום."),

        ("איפה המידע נשמר",
         "המידע נשמר בשירותי Google: מסד הנתונים של Firebase (בשרתים באירופה), " +
         "יומן Google של המורה (מועד השיעור, שם התלמיד והכתובת), ומיילים נשלחים דרך Gmail. " +
         "הגישה מוגנת בהתחברות, וכל משתמש יכול לגשת רק למידע שלו."),

        ("ילדים",
         "הורה יכול לרשום את ילדיו בחשבון שלו. במקרה כזה רק ההורה מתחבר לאפליקציה, " +
         "וכל ההתראות והמיילים נשלחים להורה."),

        ("מחיקת המידע",
         "אפשר למחוק את החשבון בכל רגע מעמוד \"הפרופיל שלי\" ← \"מחיקת החשבון\". " +
         "המחיקה מוחקת את הפרטים שלכם ואת השיעורים העתידיים ומבטלת את ההתחברות. " +
         "שיעורים שכבר התקיימו (תאריך, שם, מחיר ומצב תשלום) נשמרים אצל המורה לצורך רישום הכנסות וקבלות, כנדרש בחוק."),

        ("יצירת קשר",
         "לכל שאלה על המידע שלכם, או לבקשה לעדכן או למחוק אותו, אפשר לפנות לאופק דרך \"צור קשר עם המורה\" בתפריט האפליקציה."),
    };

    public PrivacyPolicyPage()
    {
        Title = "מדיניות פרטיות";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = Colors.White;

        var stack = new VerticalStackLayout { Padding = 25, Spacing = 8 };
        stack.Children.Add(new Label { Text = "מדיניות פרטיות", FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#2B0B98") });
        stack.Children.Add(new Label { Text = $"עודכן לאחרונה: {LastUpdated}", FontSize = 13, TextColor = Color.FromArgb("#6B7280") });

        foreach (var (title, body) in Sections)
        {
            stack.Children.Add(new Label { Text = title, FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#333333"), Margin = new Thickness(0, 12, 0, 0) });
            stack.Children.Add(new Label { Text = body, FontSize = 15, TextColor = Color.FromArgb("#4B5563"), LineBreakMode = LineBreakMode.WordWrap });
        }

        Content = new ScrollView { Content = stack };
    }
}
