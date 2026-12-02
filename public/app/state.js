// מצב משותף לכל המסכים
export const state = {
    user: null,        // משתמש Firebase
    profile: null,     // /Students/{uid}
    rules: {           // חוקי היומן (מתעדכנים מהשרת עם כל טעינת יומן)
        breakMinutes: 15, cancelMinHours: 4, dayStart: 600, lastStart: 1260, fridayEnd: 840,
        maxDaysAhead: 14, minMinutesAhead: 60, slotMinutes: 15, onlineEnabled: false
    }
};

/** ילדים בחשבון משפחתי, ממוינים לפי שם: [[id, kid], ...] */
export function kidList() {
    const p = state.profile;
    if (!p || !p.IsParent || !p.Kids) return [];
    return Object.entries(p.Kids).filter(([, k]) => k && k.FullName && k.FullName.trim())
        .sort((a, b) => a[1].FullName.localeCompare(b[1].FullName, "he"));
}
export const isFamily = () => !!(state.profile && state.profile.IsParent);

/** "מתמטיקה" / "נועה · מתמטיקה" */
export const lessonTitle = l => (l.KidId ? `${l.StudentName} · ` : "") + (l.Subject || "שיעור");

export const GRADES = ["א'", "ב'", "ג'", "ד'", "ה'", "ו'", "ז'", "ח'", "ט'", "י'", "י\"א", "י\"ב"];
export const UNITS = ["3 יחידות", "4 יחידות", "5 יחידות", "חטיבת ביניים/יסודי (ללא יחידות)"];
