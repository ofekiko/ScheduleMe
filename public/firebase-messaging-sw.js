// ==========================================
// Service worker להתראות פוש באתר (גם כשהאתר סגור).
// השרת שולח הודעה עם notification + webpush.fcmOptions.link, והספרייה של פיירבייס מציגה אותה
// ופותחת את הקישור בלחיצה. חייב לשבת בשורש האתר (scope "/").
// ==========================================
importScripts("https://www.gstatic.com/firebasejs/10.12.2/firebase-app-compat.js");
importScripts("https://www.gstatic.com/firebasejs/10.12.2/firebase-messaging-compat.js");

firebase.initializeApp({
    apiKey: "AIzaSyB_c3dOn0-Vx8r66F12z7bNRYmMiUs41Dg",
    authDomain: "ofeks-app.firebaseapp.com",
    projectId: "ofeks-app",
    messagingSenderId: "787218808612",
    appId: "1:787218808612:web:c667ea0fce1228ddfefdb1"
});

firebase.messaging();
