# SLOP_TEXT.md: text suggestions for ScheduleMe

Status (08/12/2026): all items T1-T38 and the privacy sync below are applied, in the app, the website and the emails (commits 22acd03, 3a03e96 and the privacy commit after them). Where the wording in the code differs from a suggestion here, the code is the final version. The teacher action-sheet emoji prefixes (section A) were not changed.

Line numbers are from commit f9e5648. Where an item covers a pattern that repeats, the main spots are listed and the rest are marked "and similar".

Overall: most of the copy is already plain and specific. The terms, privacy and delete-account pages read like a person wrote them, and the error messages mostly say what failed. The slop is concentrated in four places:
- success popups that cheer instead of informing
- the generic "שגיאה" title
- formal, translated phrasing ("אנא", "האם אתה בטוח שברצונך")
- a few emoji and symbol glyphs on the website

The app and the website also say the same thing in different words in several places.

---

## A. Emoji and symbols in visible text (breaks the no-emoji rule)

### T1
- Where: public/app/push.js:117
- Now: ההתראות הופעלו 🔔
- Suggest: ההתראות הופעלו
- Why: emoji in a toast. The toast itself already confirms the action.

### T2
- Where: public/app/push.js:158
- Now: 1. לוחצים על כפתור השיתוף ⬆️ למטה ב-Safari
- Suggest: 1. לוחצים על כפתור השיתוף (ריבוע עם חץ למעלה) למטה ב-Safari
- Why: emoji inside an alert. Describe the button in words, as the install help in menu.js does with an icon.

### T3
- Where: public/app/push.js:193
- Now: פעילות בדפדפן הזה ✓
- Suggest: פעילות בדפדפן הזה
- Why: a decorative check glyph. The words already say the state.

### T4
- Where: public/app/calendar.js:449
- Now: כדי לקבוע שיעור, הוסיפו את הילדים ב"פרופיל" (בתפריט ☰).
- Suggest: כדי לקבוע שיעור, הוסיפו את הילדים ב"פרופיל" שבתפריט.
- Why: the ☰ glyph is used as an icon inside running text.

Not text, but related: the teacher action sheets in the app (AdminDashboardPage.xaml.cs:436-439, 617-619, 657, 729-734, 841-848, 1000, 1018-1019; PaymentsPage.cs:419-422, 559-562) put emojis at the start of strings. PopupHost.SplitEmoji (Controls/PopupHost.xaml.cs:30-46) turns them into Material icons before display, so users never see the emojis. They should still be replaced by passing the icon name directly (PopupAction already has an Icon field). That change is code only, so it is listed in the final report rather than here.

---

## B. Success popups that cheer instead of informing

### T5
- Where: Pages/Login/LoginPage.xaml.cs:160
- Now: מעולה! / התחברת בהצלחה. / [המשך]
- Suggest: remove the popup and open the home screen directly.
- Why: the user can see they are logged in. The popup adds a tap and an exclamation mark. The website has no such popup.

### T6
- Where: Pages/Login/LoginPage.xaml.cs:147
- Now: שלום המורה! / התחברת בהצלחה כמנהל המערכת. / [המשך]
- Suggest: remove the popup.
- Why: same as T5. "מנהל המערכת" is corporate wording for a one-teacher app.

### T7
- Where: Pages/Login/RegisterPage.xaml.cs:140
- Now: מעולה! / ברוך הבא {name}!\nההרשמה בוצעה בהצלחה. / [המשך]
- Suggest: נרשמת / ההרשמה הושלמה, {name}. / [המשך]
- Why: two exclamation marks. "בוצעה בהצלחה" is bureaucratic, and "ברוך הבא" is masculine only.

### T8
- Where: public/app/main.js:185
- Now: ברוכים הבאים! / ההרשמה בוצעה בהצלחה, ${profile.FullName}. / [המשך]
- Suggest: נרשמת / ההרשמה הושלמה, ${profile.FullName}. / [המשך]
- Why: same as T7, and it matches the app.

### T9
- Where: Pages/Student/StudentProfilePage.xaml.cs:124
- Now: הצלחה / הפרטים עודכנו בהצלחה! / [סגור]
- Suggest: a toast that says הפרטים נשמרו, with no popup
- Why: "הצלחה" as a title says nothing, and "בהצלחה" plus "!" repeats it. The website (profile.js:58) already says "הפרטים נשמרו".

### T10
- Where: Pages/Student/StudentCalendarPage.xaml.cs:1333
- Now: בוטל / השיעור בוטל בהצלחה. / [אישור]
- Suggest: a toast that says השיעור בוטל
- Why: "בהצלחה" is filler. The website (calendar.js:675) already says "השיעור בוטל".

### T11
- Where: Pages/Student/StudentCalendarPage.xaml.cs:1306
- Now: הועבר! / השיעור הועבר ל-{date} בשעה {time}. / [מעולה]
- Suggest: השיעור הועבר / השיעור הועבר ל-{date} בשעה {time}. / [סגור]
- Why: exclamation mark in the title and a cheering button.

### T12: "מעולה" as a button label
- Where: Pages/Shared/LessonAttachmentsPage.cs:182, Pages/Student/StudentCalendarPage.xaml.cs:1093 and 1272, Pages/Teacher/SettingsPage.Vacations.cs:159, Pages/Teacher/TeacherMessagesPage.cs:332, public/app/calendar.js:517 and 578
- Now: [מעולה]
- Suggest: [סגור] in the app, [סגירה] on the website (see T36)
- Why: the button speaks enthusiasm on the user's behalf. What it actually does is close the popup.

### T13
- Where: Pages/Login/LoginPage.xaml.cs:310, Pages/Student/StudentProfilePage.xaml.cs:168
- Now: נשלח בהצלחה
- Suggest: נשלח
- Why: "בהצלחה" adds nothing. The website already uses "נשלח" (main.js:108, profile.js:82).

---

## C. Generic error titles

### T14: "שגיאה" as a dialog title
- Where: about 60 places. The most visible:
  - Pages/Student/LessonNotesPage.cs:46
  - Pages/Student/MessagesPage.cs:212, 241, 283
  - Pages/Student/MyLessonsPage.cs:56
  - Pages/Student/StudentCalendarPage.xaml.cs:171, 195, 975, 1132, 1380
  - Pages/Student/StudentProfilePage.xaml.cs:55, 129, 172
  - Pages/Teacher/PaymentsPage.cs:169, 487, 618
  - Pages/Teacher/SettingsPage.cs:262, 376
  - public/app/calendar.js:50, 60, 585, 664
  - public/app/lessons.js:29, 100
  - public/app/menu.js:159, 197, 217
  - and similar
- Now (example, LessonNotesPage.cs:46): שגיאה / לא הצלחנו לטעון את הסיכומים.
- Suggest (pattern): the title names what failed, and the body says what to do. Example: הסיכומים לא נטענו / נסו שוב בעוד רגע.
- Why: "שגיאה" is the default title of a dialog box. Some screens already do this well ("השיעור לא נקבע", "החשבון לא נמחק", "ההעלאה נכשלה"), so this brings the rest in line.

### T15: form checks shown as error popups
- Where: Pages/Login/RegisterPage.xaml.cs:63, 69, 75, 81, 87, 94, 101; Pages/Student/StudentProfilePage.xaml.cs:75, 85, 92
- Now: שגיאה / הסיסמאות אינן תואמות. אנא נסה/י שוב. / [הבנתי] (and similar)
- Suggest: show the message as red text under the form with no popup and no title, as the website registration already does (main.js:164-170).
- Why: a missing field is not an "error", and a popup with "הבנתי" for every field is heavy.

### T16
- Where: Pages/Teacher/AdminDashboardPage.xaml.cs:95
- Now: שגיאת תקשורת / לא הצלחנו לטעון נתונים מהענן.
- Suggest: היומן לא נטען / בדוק את החיבור ונסה שוב.
- Why: "מהענן" is technical jargon, and "נתונים" is vague. The thing that failed is the calendar.

### T17
- Where: Pages/Login/RegisterPage.xaml.cs:146
- Now: שגיאת הרשמה / התרחשה שגיאה מול השרת:\n{ex.Message}
- Suggest: ההרשמה נכשלה / followed by the same three messages the website uses (main.js:188-189): כבר יש חשבון עם האימייל הזה. אפשר להתחבר. / הסיסמה חלשה מדי. / ההרשמה נכשלה. בדקו את החיבור ונסו שוב.
- Why: it shows raw exception text (often English) to a new user.

### T18
- Where: Pages/Teacher/AdminDashboardPage.xaml.cs:509 (לא בוצע), 515, 611, 986 (הפעולה נכשלה. נסה שוב.)
- Suggest: name the action. For example: השיעור לא נקבע (515), החסימה לא בוטלה (611), השיעור לא הועבר (986).
- Why: "הפעולה" and "לא בוצע" leave the teacher guessing which tap failed.

### T19
- Where: Services/CloudFunctions.cs:283, 285, 292
- Now: אירעה שגיאה בשרת. נסה שוב. / תשובה לא צפויה מהשרת.
- Suggest: משהו השתבש. נסו שוב בעוד רגע.
- Why: "שרת" and "תשובה לא צפויה" are developer words, and "אירעה" is formal. These reach students.

---

## D. Formal or translated phrasing

### T20
- Where: Pages/Login/LoginPage.xaml.cs:100
- Now: שגיאה / אנא הזן אימייל וסיסמה.
- Suggest: inline text: צריך למלא אימייל וסיסמה.
- Why: "אנא הזן" is formal and masculine only. The website says "הכניסו אימייל וסיסמה."

### T21
- Where: Pages/Login/LoginPage.xaml.cs:298
- Now: אנא הזן את כתובת האימייל שאיתה נרשמת:
- Suggest: באיזה אימייל נרשמת?
- Why: same as T20.

### T22
- Where: Pages/Login/RegisterPage.xaml.cs:63, 87
- Now: אנא מלא/י את כל השדות כדי להמשיך. / הסיסמאות אינן תואמות. אנא נסה/י שוב.
- Suggest: צריך למלא את כל השדות. / הסיסמאות לא זהות.
- Why: "אנא" plus slash-gender reads like a form letter.

### T23
- Where: Pages/Student/StudentCalendarPage.xaml.cs:1312, 1313
- Now: האם אתה בטוח שברצונך לבטל את השיעור הזה? (and the recurring version)
- Suggest: לבטל את השיעור הזה? / לבטל את השיעור הקבוע רק לשבוע הזה?
- Why: a calque of "Are you sure you want to", and masculine only. The website (calendar.js:669) already uses the short form.

### T24
- Where: Pages/Teacher/AdminDashboardPage.xaml.cs:670
- Now: title ביטול שיעור, body האם אתה בטוח שברצונך למחוק את השיעור של {name}?\nהתלמיד יקבל התראה ומייל., button כן, מחק
- Suggest: title ביטול שיעור, body לבטל את השיעור של {name}?\nהתלמיד יקבל התראה ומייל., button כן, בטל
- Why: the calque again, plus the title says "cancel" while the body and button say "delete".

### T25
- Where: Pages/Teacher/AdminDashboardPage.xaml.cs:579, 589
- Now: האם תרצה לבטל את החסימה מהשבוע הזה והלאה? (היסטוריית החסימות תישמר) / האם תרצה לפנות את המשבצת הזו בחזרה?
- Suggest: לבטל את החסימה מהשבוע הזה והלאה? / לפנות את השעה הזו?
- Why: "האם תרצה" is padding. The parenthetical about history answers a question nobody asked.

### T26
- Where: Pages/Teacher/AdminDashboardPage.xaml.cs:639
- Now: פעולה זו תבטל את השיעור מהשבוע הזה והלאה. היסטוריית השיעורים בעבר תישמר.\nהתלמיד יקבל התראה ומייל. להמשיך?
- Suggest: השיעור יבוטל מהשבוע הזה והלאה. שיעורים שכבר היו נשארים ברשימת התשלומים.\nהתלמיד יקבל התראה ומייל.
- Why: "פעולה זו" is formal, and "היסטוריית השיעורים בעבר" says "past" twice. "להמשיך?" repeats what the buttons already ask.

### T27
- Where: functions/scheduling.js:854
- Now: לא ניתן לחסום את הזמן הזה כי כבר יש בו שיעור או חסימה. אנא פנה את המשבצת קודם.
- Suggest: אי אפשר לחסום את הזמן הזה כי כבר יש בו שיעור או חסימה. קודם צריך לפנות אותו.
- Why: "אנא" and "משבצת" are formal.

### T28
- Where: Pages/Student/StudentCalendarPage.xaml.cs:935 and 953
- Now (935): ניתן לבטל שיעור עד {h} שעות לפני תחילתו. לביטול שיעור לאחר מועד זה, יש לפנות לאופק.\nביטול מאוחר (דרך אופק) כרוך בתשלום לפי התקנון: 50 ₪, פחות משעתיים לפני השיעור - 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.
- Suggest (both): אפשר לבטל או להעביר באפליקציה עד {h} שעות לפני השיעור. עכשיו צריך לפנות לאופק.\nלפי התקנון: ביטול מאוחר 50 ₪, פחות משעתיים לפני השיעור 100 ₪, ואם התלמיד לא נמצא כשהמורה מגיע - מחיר מלא.
- Why: "ניתן / לאחר מועד זה / כרוך בתשלום" is legal register inside a phone popup. The two messages say the same thing in different words.

### T29
- Where: Pages/Teacher/SettingsPage.cs:115 (להתנתק ממערכת הניהול?), Controls/StudentMenu.cs:182 (להתנתק מהאפליקציה?)
- Suggest: להתנתק?
- Why: the website (menu.js:90) already says just "להתנתק?". "מערכת הניהול" is corporate.

---

## E. Emails and push notifications

### T30: the "נתראה!" sign-off
- Where: functions/index.js:102, 103 (מחכה לך!), 110, 111; functions/scheduling.js:630, 958, 1133, 1167, 1351
- Suggest: keep it only in the lesson reminders (index.js:102-111). Remove it from the emails that confirm a change the student made themselves (scheduling.js:1133, 1167, 1351). In those three it closes a receipt for an action the student just took, so it reads automatic.
- Why: a fixed cheerful closer on every message is the template signal that readers notice first.

### T31
- Where: functions/scheduling.js:750
- Now: מוזמן/ת לקבוע שיעור אחר דרך האפליקציה.
- Suggest: אפשר לקבוע שיעור אחר באפליקציה.
- Why: "מוזמן/ת" is a stock phrase. The teacher-cancel email (line 724) already says "אפשר לקבוע שיעור אחר דרך האפליקציה."

### T32
- Where: functions/scheduling.js:724, 801; functions/vacations.js:86
- Now: אם יש שאלות, אפשר פשוט להשיב למייל הזה.
- Suggest: לשאלות אפשר להשיב למייל הזה.
- Why: "פשוט" is filler. The same sentence ends three different emails.

---

## F. Account deletion

### T33
- Where: Pages/Student/StudentProfilePage.xaml.cs:155, public/app/profile.js:91
- Now: החשבון נמחק / החשבון נמחק. תודה שלמדת עם אופק!
- Suggest: החשבון נמחק / תודה שלמדת עם אופק.
- Why: the body repeats the title, and the "!" turns a deletion receipt into a cheer.

### T34
- Where: public/app/profile.js:88
- Now: בטוח? / זו הפעם האחרונה לחזור בך. למחוק את החשבון לצמיתות?
- Suggest: בטוח/ה? / למחוק את החשבון לצמיתות?
- Why: "זו הפעם האחרונה לחזור בך" is dramatic, and "לצמיתות" already says it. The result matches the app (StudentProfilePage.xaml.cs:140).

---

## G. Consistency between the app and the website

These are not AI patterns. But the same product speaking two ways reads as unedited, which is the same effect.

### T35: login and register labels
- Where: app Pages/Login/LoginPage.xaml:45 (התחברות), 48 (תלמיד/ה חדש/ה? הרשמה); web public/app/main.js:92 (כניסה), 113 (אין לך חשבון? להרשמה)
- Suggest: כניסה and אין לך חשבון? להרשמה in both
- Why: one product, one label.

### T36: how the user is addressed
- Where: the app mixes masculine imperative (נסה שוב, בדוק, בחר כיתה, שמור, צרף), slash forms (הקלד/י, בחר/י שעה) and plural (נסו שוב). The website and the terms ("כתוב בלשון רבים") use plural. Examples: Pages/Login/RegisterPage.xaml:134, 156, 191; Pages/Shared/LessonAttachmentsPage.cs:65, 133; Pages/Student/StudentCalendarPage.xaml.cs:752, 1082, 1201; Pages/Student/StudentProfilePage.xaml.cs:151, 168
- Suggest: plural on all student screens (בחרו כיתה, נסו שוב, שתרצו, צרפו). The teacher screens can stay masculine since only you use them.
- Why: matches the website and the terms.

### T37: button verbs
- Where: app סגור / שמור / שמור שינויים / שמור הגדרות; web סגירה / שמירה
- Suggest: the noun form in both (סגירה, שמירה, שמירת השינויים, שמירת ההגדרות)
- Why: Hebrew UI convention, and it matches the website.

### T38: menu path on the delete-account page
- Where: public/delete-account/index.html:27
- Now: נכנסים לתפריט ← "הפרופיל שלי". לוחצים על "מחיקת החשבון" ומאשרים.
- Suggest: נכנסים לתפריט ← "פרופיל". לוחצים על "מחיקת החשבון" ומאשרים.
- Why: no screen is called "הפרופיל שלי". The menu item is "פרופיל" (app and web). The privacy page uses "פרופיל" ← "הפרטים שלי".

---

## Checked and left as is

- Terms (Pages/Login/TermsPage.cs, public/terms/index.html): plain, concrete, with numbers and named services.
- Privacy (public/privacy/index.html): the same. The line "לא לפרסום ולא למכירת מידע" is a negative construction, but it is a real commitment, so it stays.
- Waitlist and payment-reminder texts ("מי שקובע ראשון - מקבל אותה", "רק תזכורת קטנה"): sound like a person.
- Empty states ("עדיין אין סיכומים", "אין הודעות"): short, and each says what will appear there.
- Time greetings on the home screen (בוקר טוב / צהריים טובים / ערב טוב): fine.

## Content gap (not slop, but you should know)

The in-app privacy page (Pages/Login/PrivacyPolicyPage.cs) is older than the web page (public/privacy/index.html, updated 08/12/2026). The app version is missing:
- the "הזכויות שלכם" section, including the 21-day answer time
- "אין חובה חוקית למסור את המידע"
- that Calendar, Gmail and Meet may store data outside Israel and Europe
- that lessons are deleted 3 months after they happen and only a monthly income summary remains (the app says completed lessons are kept "כנדרש בחוק", with no time limit)
- the browser push identifier

That is a factual mismatch on a legal page. I did not change it, because it is Hebrew text. If you want, I can make the app page match the web page word for word.
