# ScheduleMe

A scheduling and management system for a private tutoring business: an Android app, a web app, and a serverless backend. Students and parents book lessons themselves; the teacher manages the calendar, payments, and communication from one place.

It is in daily use by real students and parents.

Live web app: https://schedule-me-tutor.web.app

Screenshots from the web app, signed in as a test student account:

| Home | Booking a lesson | Booking (dark) |
|---|---|---|
| <img src="docs/screens/home-light.png" width="240" alt="Student home screen"> | <img src="docs/screens/booking-light.png" width="240" alt="Booking calendar with free time slots"> | <img src="docs/screens/booking-dark.png" width="240" alt="Booking calendar in dark mode"> |

| First-run guide | Worksheets | Menu |
|---|---|---|
| <img src="docs/screens/guide-dark.png" width="240" alt="First-run guide explaining the app"> | <img src="docs/screens/worksheets-dark.png" width="240" alt="Worksheets by grade"> | <img src="docs/screens/menu-light.png" width="240" alt="Side menu with appearance setting"> |

## What it does

For students and parents
- Book, move, and cancel lessons in a live calendar that shows only the times that are really free
- Request a fixed weekly lesson; the teacher approves or declines
- Join a waitlist for a full time slot and get notified (and the slot held) when it opens
- Parent accounts that book for several children
- Lesson notes and files from the teacher, practice worksheets by grade
- Reminders the day before and on the day of each lesson, by push notification or email
- Messages from the teacher, feedback form, self-service account deletion

For the teacher
- Dashboard of today's and upcoming lessons, pending requests, and messages
- Approve or decline bookings and weekly-lesson requests
- Payments tracking per student, with one-tap WhatsApp payment reminders
- Monthly summary and earnings, including late-cancellation fees
- Working hours, breaks, vacations (with a preview of affected lessons), and booking rules
- Every lesson is added to, updated in, and removed from the teacher's Google Calendar automatically
- Broadcast and direct messages to students

## Architecture

```
 Android app (.NET MAUI)        Web app (vanilla JS, PWA)
            \                        /
             \   Firebase Auth      /
              v                    v
        Cloud Functions (Node.js)  <-- all booking, cancel, move and admin actions
              |        |       \
   Realtime Database  Storage   Google Calendar API, Gmail, FCM push
   (security rules)  (files)
```

- Both clients are thin. Every action that changes the schedule goes through a callable Cloud Function, so the rules (working hours, buffers, conflicts, cancellation policy) live in one place and cannot be bypassed from a client.
- Concurrent bookings of the same slot are prevented with a per-day lock built on Realtime Database transactions.
- Clients read data directly, limited by database security rules: each student can read and write only their own record, and admin data is readable only by the teacher.
- Scheduled functions send reminders, release expired waitlist holds, expire unanswered requests, clean up old files, back up the database daily, and email a daily digest of client-side errors.
- Database triggers keep the waitlist, Google Calendar, and push notifications in sync when lessons are created, moved, or cancelled.

## Tech stack

| Part | Technology |
|---|---|
| Mobile app | .NET 10 MAUI (C#, XAML), Android |
| Web app | JavaScript ES modules, no framework, installable PWA, web push |
| Backend | Firebase Cloud Functions (Node.js 22), Realtime Database, Storage, Auth |
| Notifications | Firebase Cloud Messaging (app and browser), email via Nodemailer |
| Integrations | Google Calendar API |
| Tests | Node test runner (security rules and scheduling logic) |

About 15,000 lines of C# and XAML, 4,800 lines of backend JavaScript, and 3,900 lines of web client code.

## Design details

- Full right-to-left Hebrew interface in both clients
- Light and dark themes, with a matching look across the app and the web app
- Loading, empty, and error states for every screen; errors from both clients are logged and reported daily

## Project structure

```
Pages/          MAUI screens (Login, Student, Teacher, Shared)
Controls/       Reusable MAUI controls (popups, sheets, menus, kids editor)
Services/       Firebase access, Cloud Functions client, live schedule updates, logging
Helpers/        Theme, Israel time, calendar export
functions/      Cloud Functions: scheduling, waitlist, payments, notifications, maintenance
functions/test/ Security rules and logic tests
public/         Web app, privacy policy, terms, worksheets
database.rules.json   Realtime Database security rules
```

## Running locally

Backend tests:

```
cd functions
npm install
npm test
```

The app and web app connect to a Firebase project. To run your own copy, create a Firebase project, replace `google-services.json`, `GoogleService-Info.plist`, and the config in `public/app/firebase.js`, then deploy with `firebase deploy`.

## Author

Built and maintained by Ofek Kaharizi ([LinkedIn](https://www.linkedin.com/in/ofek-kaharizi/)).
