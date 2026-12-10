// ==========================================
// חיבור ל-Firebase (אותו פרויקט ואותן פונקציות ענן כמו אפליקציית האנדרואיד)
// ==========================================
import { initializeApp } from "https://www.gstatic.com/firebasejs/10.12.2/firebase-app.js";
import {
    getAuth, onAuthStateChanged, signInWithEmailAndPassword, createUserWithEmailAndPassword,
    sendPasswordResetEmail, signOut
} from "https://www.gstatic.com/firebasejs/10.12.2/firebase-auth.js";
import { getDatabase, ref, get, set, update, push, remove, onValue } from "https://www.gstatic.com/firebasejs/10.12.2/firebase-database.js";
import { getFunctions, httpsCallable } from "https://www.gstatic.com/firebasejs/10.12.2/firebase-functions.js";
import { getStorage, ref as storageRef, uploadBytes } from "https://www.gstatic.com/firebasejs/10.12.2/firebase-storage.js";

export const app = initializeApp({
    apiKey: "AIzaSyB_c3dOn0-Vx8r66F12z7bNRYmMiUs41Dg",
    authDomain: "ofeks-app.firebaseapp.com",
    databaseURL: "https://ofeks-app-default-rtdb.europe-west1.firebasedatabase.app",
    projectId: "ofeks-app",
    storageBucket: "ofeks-app.firebasestorage.app",
    messagingSenderId: "787218808612",
    appId: "1:787218808612:web:c667ea0fce1228ddfefdb1"
});

export const auth = getAuth(app);
const db = getDatabase(app);
const functions = getFunctions(app, "europe-west1");
const storage = getStorage(app);

export const TEACHER_EMAIL = "ofekiko89@gmail.com";
export const TEACHER_PHONE = "0558824368";
export const MAX_FILE_BYTES = 15 * 1024 * 1024;

export { onAuthStateChanged, signOut };

// ---------------- התחברות / הרשמה ----------------

export const login = (email, password) => signInWithEmailAndPassword(auth, email.trim(), password);
export const resetPassword = email => sendPasswordResetEmail(auth, email.trim());

/** יוצר משתמש ושומר את הפרופיל ב-/Students/{uid} - אותם שדות כמו בהרשמה באפליקציה. */
export async function register(email, password, profile) {
    email = email.trim();
    let user, created = false;
    try {
        user = (await createUserWithEmailAndPassword(auth, email, password)).user;
        created = true;
    } catch (e) {
        // הרשמה קודמת שנעצרה באמצע (נוצר חשבון אבל הפרטים לא נשמרו): עם אותה סיסמה - משלימים אותה
        if (!/email-already/i.test(e.code || "")) throw e;
        try { user = (await signInWithEmailAndPassword(auth, email, password)).user; } catch { throw e; }
        if ((await get(ref(db, `Students/${user.uid}`)).catch(() => null))?.exists()) { await signOut(auth); throw e; }
    }
    const data = {
        ...profile,
        Email: (user.email || email).toLowerCase(),
        RegistrationDate: new Date().toISOString().replace("T", " ").slice(0, 19)
    };
    // מיד אחרי יצירת החשבון החיבור למסד עוד יכול להיות בלי ההרשאה החדשה - מנסים שוב אחרי רגע
    let lastError;
    for (let attempt = 0; attempt < 3; attempt++) {
        try {
            await user.getIdToken(attempt > 0);
            await set(ref(db, `Students/${user.uid}`), data);
            return user;
        } catch (e) {
            lastError = e;
            await new Promise(r => setTimeout(r, 800 * (attempt + 1)));
        }
    }
    logClientError("web.register", `${lastError?.code || ""} ${lastError?.message || lastError} | ${navigator.userAgent}`);
    // לא משאירים חשבון בלי פרטים: אחרת בניסיון הבא "כבר יש חשבון עם האימייל הזה"
    if (created) await user.delete().catch(() => signOut(auth));
    else await signOut(auth);
    throw lastError;
}

export async function loadProfile() {
    const uid = auth.currentUser && auth.currentUser.uid;
    if (!uid) return null;
    const snap = await get(ref(db, `Students/${uid}`));
    return snap.exists() ? snap.val() : null;
}

/** עדכון חלקי (לא מוחק שדות אחרים כמו FcmToken). */
export const saveProfile = changes => update(ref(db, `Students/${auth.currentUser.uid}`), changes);

/**
 * "הודעות": הודעות של אופק לכולם (/Broadcasts) + ההתראות האישיות (/Inbox/{uid}), מהחדש לישן,
 * ומתי התלמיד פתח את המסך בפעם האחרונה (בשביל הנקודה האדומה).
 */
export async function loadMessages() {
    const uid = auth.currentUser.uid;
    const [b, i, seen, hid] = await Promise.all([get(ref(db, "Broadcasts")), get(ref(db, `Inbox/${uid}`)),
        get(ref(db, `Students/${uid}/MessagesSeenAt`)), get(ref(db, `Students/${uid}/HiddenBroadcasts`))]);
    const hidden = hid.val() || {};
    const items = [
        ...Object.entries(b.val() || {}).filter(([k, m]) => m && !hidden[k]).map(([k, m]) => ({ Key: k, Title: "הודעה מאופק", Body: m.Text || "", At: m.At || 0, FromTeacher: true })),
        ...Object.entries(i.val() || {}).filter(([, m]) => m).map(([k, m]) => ({ Key: k, Title: m.Title || "", Body: m.Body || "", At: m.At || 0, FromTeacher: false }))
    ].sort((x, y) => y.At - x.At);
    return { items, seenAt: seen.val() || 0 };
}
/** ה-X על הודעה: התראה אישית נמחקת; הודעה של אופק לכולם רק מוסתרת אצל התלמיד הזה. */
export const deleteMessage = m => m.FromTeacher
    ? set(ref(db, `Students/${auth.currentUser.uid}/HiddenBroadcasts/${m.Key}`), true)
    : set(ref(db, `Inbox/${auth.currentUser.uid}/${m.Key}`), null);
export const markMessagesSeen =() => set(ref(db, `Students/${auth.currentUser.uid}/MessagesSeenAt`), Date.now());
export const saveLastBooking = b => set(ref(db, `Students/${auth.currentUser.uid}/LastBooking`), b);

/** ספריית דפי העבודה: { title, items } (כל משתמש מחובר יכול לקרוא; רק המורה מוסיף, מהאפליקציה). */
export async function loadWorksheets() {
    const snap = await get(ref(db, "Worksheets"));
    const v = snap.exists() ? snap.val() : {};
    const items = Object.entries(v.Items || {}).map(([id, w]) => ({ ...w, Id: id }));
    return { title: v.Title || null, items };
}

/** טוקן התראות של דפדפן (push.js). */
/**
 * מאזין ל"היומן השתנה" (/ScheduleStamp/At, השרת מעדכן בכל שינוי) וקורא ל-onChange - לא על הערך הראשון.
 * מחזיר פונקציה שמפסיקה להאזין.
 */
export function watchSchedule(onChange) {
    let last;
    return onValue(ref(db, "ScheduleStamp/At"), snap => {
        const v = snap.val();
        if (last === undefined) { last = v; return; }
        if (v !== last) { last = v; onChange(); }
    }, () => { });
}

export const savePushToken = (uid, id, data) => set(ref(db, `Students/${uid}/WebPush/${id}`), data);
export const removePushToken = (uid, id) => remove(ref(db, `Students/${uid}/WebPush/${id}`));

/** דיווח תקלה ל-/ClientErrors (החוקים מאפשרים רק להוסיף; המורה מקבל סיכום יומי). */
export const logClientError = (where, message) => {
    const uid = auth.currentUser && auth.currentUser.uid;
    if (!uid) return;
    push(ref(db, "ClientErrors"), { At: Date.now(), Where: String(where).slice(0, 200), Message: String(message).slice(0, 4000), Uid: uid }).catch(() => {});
};

/** הערה לשיעור: נשמרת ישירות בשיעור (החוקים מאפשרים לתלמיד לעדכן רק את ההערה שלו). */
export function saveLessonNote(lesson, text) {
    const path = lesson.IsRecurring ? `RecurringLessons/${lesson.RecurringId}/StudentNotes` : `Lessons/${lesson.Id}/StudentNotes`;
    return set(ref(db, path), text);
}

/** מייל למורה (פונקציית ענן שולחת אותו). לא קריטי - שגיאה לא מפילה את הפעולה. */
export async function emailTeacher(subject, body) {
    try { await push(ref(db, "EmailQueue"), { Subject: subject, Body: body }); } catch (e) { console.warn(e); }
}

// ---------------- פונקציות ענן ----------------

async function call(name, data) {
    try {
        const res = await httpsCallable(functions, name)(data || {});
        return res.data;
    } catch (e) {
        // השרת מחזיר הודעות שגיאה בעברית (HttpsError) - מציגים אותן כמו שהן
        const err = new Error(e && e.message && !/^internal$/i.test(e.message) ? e.message : "משהו השתבש. בדקו את החיבור ונסו שוב.");
        err.code = e && e.code;
        throw err;
    }
}

const keyOf = l => ({ kind: l.IsRecurring ? "recurring" : "lesson", id: l.IsRecurring ? l.RecurringId : l.Id });

export const api = {
    getSchedule: (from, to, includeHistory = false) => call("getSchedule", { from, to, includeHistory }),
    bookLesson: (b) => call("bookLesson", { notes: "", online: false, dryRun: false, ...b }),
    cancelLesson: l => call("cancelLesson", { date: l.DateString, ...keyOf(l) }),
    requestRecurring: (lessonId, cancel = false) => call("requestRecurring", { lessonId, cancel }),
    moveLesson: (l, newDate, newStart, duration) => call("moveLesson", { date: l.DateString, ...keyOf(l), newDate, newStart, duration }),
    joinWaitlist: (date, start, duration) => call("joinWaitlist", { date, start, duration }),
    leaveWaitlist: date => call("leaveWaitlist", { date }),
    setLessonOnline: (l, online) => call("setLessonOnline", { date: l.DateString, ...keyOf(l), online }),
    updateLessonDetails: (l, changes) => call("updateLessonDetails", { date: l.DateString, ...keyOf(l), ...changes }),
    setLessonAttachments: (l, files) =>
        call("setLessonAttachments", { date: l.DateString, ...keyOf(l), files: files.map(f => ({ path: f.Path, name: f.Name })) }),
    myLessonNotes: async () => (await call("myLessonNotes", {})).notes || [],
    deleteMyAccount: () => call("deleteMyAccount", {}),
    // משוב למורה (נשמר ברשימת המשוב ונשלח לו במייל)
    submitFeedback: text => call("submitFeedback", { text })
};

/** מעלה קובץ לתיקייה של התלמיד (StudentFiles/{uid}); מצורף לשיעור רק אחרי setLessonAttachments. */
export async function uploadStudentFile(file) {
    const ext = (file.name.match(/\.[A-Za-z0-9]{1,8}$/) || [""])[0];
    const rand = crypto.randomUUID ? crypto.randomUUID().replace(/-/g, "") : String(Date.now()) + Math.random().toString(16).slice(2);
    const path = `StudentFiles/${auth.currentUser.uid}/${rand}${ext}`;
    await uploadBytes(storageRef(storage, path), file, { contentType: file.type || "application/octet-stream" });
    return { Name: file.name, Path: path, Size: file.size, ContentType: file.type };
}
