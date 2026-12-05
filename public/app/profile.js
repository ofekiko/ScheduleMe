// ==========================================
// פרופיל: הפרטים שלי (כולל ילדים בחשבון משפחתי), צור קשר, פרטיות, התנתקות ומחיקת חשבון
// ==========================================
import { api, saveProfile, resetPassword, auth, TEACHER_PHONE } from "./firebase.js";
import { h, icon, alertBox, confirmBox, sheet, toast, withBusy } from "./ui.js";
import { state, GRADES, UNITS } from "./state.js";
import { screen, go, logout } from "./main.js";
import { pushRow } from "./push.js";

export function renderProfile() {
    const p = state.profile || {};
    const row = (ic, text, onclick, danger = false) =>
        h("button", { class: `list-row${danger ? " danger" : ""}`, onclick }, icon(ic), text, danger ? null : icon("chevron_left", "chev"));
    screen("פרופיל", h("div", {},
        h("div", { class: "avatar" }, icon("person")),
        h("div", { class: "center", style: "font-size:22px;font-weight:600" }, p.FullName || ""),
        h("div", { class: "center", style: "color:var(--muted);font-size:14px;margin-bottom:16px", dir: "ltr" }, auth.currentUser ? auth.currentUser.email : ""),
        h("div", { class: "card", style: "padding:0 14px" },
            row("badge", "הפרטים שלי", () => go("details")), h("div", { class: "divider" }),
            row("support_agent", "צור קשר עם אופק", contact), h("div", { class: "divider" }),
            row("privacy_tip", "מדיניות פרטיות", () => window.open("/privacy/", "_blank")), h("div", { class: "divider" }),
            row("ios_share", "התקנה במסך הבית", installHelp), h("div", { class: "divider" }),
            row("logout", "התנתקות", async () => { if (await confirmBox("התנתקות", "להתנתק?", "כן, התנתק", "ביטול")) logout(); }, true))),
        { tab: "profile" });
}

async function contact() {
    const intl = "972" + TEACHER_PHONE.slice(1);
    const choice = await sheet("צור קשר עם אופק", [
        { text: "הודעת WhatsApp", icon: "chat", value: "wa" },
        { text: `התקשרות (${TEACHER_PHONE})`, icon: "call", value: "call" }], "סגירה");
    if (choice === "wa") window.open(`https://wa.me/${intl}`, "_blank");
    if (choice === "call") location.href = `tel:${TEACHER_PHONE}`;
}

function installHelp() {
    const steps = h("div", { style: "font-size:15px" },
        h("p", { style: "margin:0 0 8px;font-weight:600" }, "באייפון (Safari):"),
        h("ol", { style: "margin:0 0 12px;padding-inline-start:20px" },
            h("li", {}, "לוחצים על כפתור השיתוף ", icon("ios_share"), " בתחתית המסך"),
            h("li", {}, "בוחרים \"הוספה למסך הבית\""),
            h("li", {}, "לוחצים \"הוסף\" - ומעכשיו ScheduleMe נפתח כמו אפליקציה")),
        h("p", { style: "margin:0 0 8px;font-weight:600" }, "באנדרואיד (Chrome):"),
        h("ol", { style: "margin:0;padding-inline-start:20px" },
            h("li", {}, "לוחצים על התפריט ", icon("more_vert"), " בפינה העליונה"),
            h("li", {}, "בוחרים \"הוספה למסך הבית\" או \"התקנת אפליקציה\"")));
    return sheet("התקנה במסך הבית", [], "הבנתי", steps);
}

// ---------------- הפרטים שלי ----------------

export function renderDetails() {
    const p = state.profile || {};
    const field = (label, input) => h("div", { class: "field" }, h("label", {}, label), input);
    const input = (value, attrs = {}) => { const i = h("input", { class: "field-input", ...attrs }); i.value = value || ""; return i; };
    const select = (value, options) => {
        const s = h("select", { class: "field-input" }, h("option", { value: "" }, "בחרו"), options.map(o => h("option", { value: o }, o)));
        s.value = value || "";
        return s;
    };

    const name = input(p.FullName, { autocomplete: "name" });
    const phone = input(p.Phone, { type: "tel", dir: "ltr" });
    const address = input(p.Address);
    const parent = h("input", { type: "checkbox" }); parent.checked = !!p.IsParent;
    const grade = select(p.Grade, GRADES), units = select(p.Units, UNITS);
    const study = h("div", { class: "row2" }, field("כיתה", grade), field("יחידות", units));
    const kids = kidsEditor(p.Kids || {});
    const notif = h("input", { type: "checkbox" }); notif.checked = p.WantsNotifications !== false;
    const emails = h("input", { type: "checkbox" }); emails.checked = p.WantsEmails !== false;
    const err = h("div", { class: "error" });
    const toggle = () => {
        study.style.display = parent.checked ? "none" : "";
        kids.el.style.display = parent.checked ? "" : "none";
        if (parent.checked && kids.count() === 0) kids.add();
    };
    parent.addEventListener("change", toggle);
    toggle();

    const saveBtn = h("button", { class: "btn primary" }, "שמירה");
    saveBtn.addEventListener("click", async () => {
        err.textContent = "";
        const cleanPhone = phone.value.replace(/[-\s]/g, "");
        if (!name.value.trim() || !address.value.trim()) { err.textContent = "מלאו שם וכתובת."; return; }
        if (!/^05\d{8}$/.test(cleanPhone)) { err.textContent = "מספר הטלפון אינו תקין."; return; }
        if (parent.checked) { const e = kids.validate(); if (e) { err.textContent = e; return; } }
        const changes = {
            FullName: name.value.trim(), Phone: cleanPhone, Address: address.value.trim(),
            Grade: grade.value || p.Grade || null, Units: units.value || p.Units || null,
            WantsNotifications: notif.checked, WantsEmails: emails.checked, IsParent: parent.checked
        };
        // רשימת הילדים נשמרת רק בחשבון משפחתי (אם מכבים - היא נשארת שמורה)
        if (parent.checked) changes.Kids = kids.get();
        saveBtn.disabled = true;
        try {
            await withBusy("שומר את הפרטים...", () => saveProfile(changes));
            Object.assign(state.profile, changes);
            toast("הפרטים נשמרו");
            go("profile");
        } catch { err.textContent = "לא הצלחנו לשמור. נסו שוב."; }
        finally { saveBtn.disabled = false; }
    });

    screen("הפרטים שלי", h("div", {},
        field("שם מלא", name), field("טלפון", phone), field("כתובת (לשיעורים בבית)", address),
        h("div", { class: "card", style: "margin-bottom:12px" },
            h("label", { class: "switch-row" }, h("span", {}, "חשבון משפחתי (הורה עם ילדים)"), parent)),
        study, kids.el,
        h("div", { class: "card", style: "margin:4px 0 12px" },
            h("label", { class: "switch-row" }, h("span", {}, "תזכורות והתראות"), notif),
            h("label", { class: "switch-row" }, h("span", {}, "עדכונים במייל"), emails),
            pushRow()),
        err, saveBtn,
        h("button", { class: "btn link", style: "margin-top:8px", onclick: changePassword }, "שינוי סיסמה"),
        h("div", { class: "divider", style: "margin:16px 0" }),
        h("button", { class: "btn link", style: "color:var(--danger)", onclick: deleteAccount }, "מחיקת החשבון")),
        { tab: "profile", back: () => go("profile") });
}

async function changePassword() {
    if (!await confirmBox("שינוי סיסמה", "לשלוח לך קישור לאיפוס הסיסמה במייל?", "כן, שלח", "ביטול")) return;
    try { await resetPassword(auth.currentUser.email); await alertBox("נשלח", "בדקו את תיבת הדואר (או הספאם) כדי להגדיר סיסמה חדשה."); }
    catch { await alertBox("שגיאה", "לא הצלחנו לשלוח את מייל האיפוס."); }
}

async function deleteAccount() {
    if (!await confirmBox("מחיקת החשבון", "החשבון, הפרטים והשיעורים העתידיים שלך יימחקו. אי אפשר לבטל את זה.", "המשך", "ביטול", true)) return;
    if (!await confirmBox("בטוח?", "זו הפעם האחרונה לחזור בך. למחוק את החשבון לצמיתות?", "כן, מחק", "ביטול", true)) return;
    try { await withBusy("מוחק את החשבון...", () => api.deleteMyAccount()); }
    catch (e) { return alertBox("החשבון לא נמחק", e.message); }
    await alertBox("החשבון נמחק", "החשבון נמחק. תודה שלמדת עם אופק!");
    logout();
}

// ---------------- עורך ילדים (חשבון משפחתי) ----------------

/** רשימת ילדים לעריכה: שם, כיתה ויחידות לכל ילד. ids כמו באפליקציה ("k" + 8 תווים). */
export function kidsEditor(initial) {
    const el = h("div", {}, h("div", { class: "section-label" }, "הילדים"));
    const listEl = h("div");
    const rows = [];
    const newId = () => "k" + (crypto.randomUUID ? crypto.randomUUID().replace(/-/g, "") : Math.random().toString(16).slice(2) + "00000000").slice(0, 8);

    const add = (id = newId(), kid = {}) => {
        const name = h("input", { class: "field-input", placeholder: "שם הילד/ה" }); name.value = kid.FullName || "";
        const grade = h("select", { class: "field-input" }, h("option", { value: "" }, "כיתה"), GRADES.map(g => h("option", { value: g }, g)));
        grade.value = kid.Grade || "";
        const units = h("select", { class: "field-input" }, h("option", { value: "" }, "יחידות"), UNITS.map(u => h("option", { value: u }, u)));
        units.value = kid.Units || "";
        const row = { id, name, grade, units };
        const box = h("div", { class: "kid" },
            h("div", { class: "field" }, name),
            h("div", { class: "row2" }, grade, units),
            h("button", { class: "btn link", style: "color:var(--danger);padding:6px 0 0", onclick: e => {
                e.preventDefault();
                rows.splice(rows.indexOf(row), 1); box.remove();
            } }, "הסרה"));
        rows.push(row);
        listEl.append(box);
    };

    // שורות ריקות לגמרי לא נחשבות
    const filled = () => rows.filter(r => r.name.value.trim() || r.grade.value || r.units.value);

    for (const [id, kid] of Object.entries(initial || {})) if (kid) add(id, kid);
    el.append(listEl, h("button", { class: "btn secondary", style: "margin-bottom:12px", onclick: e => { e.preventDefault(); add(); } }, "הוספת ילד/ה"));

    return {
        el, add: () => add(), count: () => rows.length,
        get: () => Object.fromEntries(filled().map(r => [r.id, { FullName: r.name.value.trim(), Grade: r.grade.value || null, Units: r.units.value || null }])),
        // אותם חוקים כמו באפליקציה (KidsEditor.Validate)
        validate: () => {
            const f = filled();
            if (!f.length) return "צריך להוסיף לפחות ילד/ה אחד/ת.";
            if (f.some(r => !r.name.value.trim() || !r.grade.value || !r.units.value)) return "לכל ילד/ה צריך למלא שם, כיתה ויחידות לימוד.";
            const names = f.map(r => r.name.value.trim());
            if (new Set(names).size !== names.length) return "לשני ילדים יש אותו שם. כדאי להוסיף שם משפחה או כינוי כדי להבדיל ביניהם.";
            return null;
        }
    };
}
