# What account deletion removes

A Learner deletes their account on the *Account* page (`POST /api/auth/delete-account`). It needs an explicit confirmation and, for registered Learners, the password. The account always comes from the access token, so nobody can name another one. Everything below happens at once, in one transaction, and cannot be undone.

`DeleteAccountTests` searches every row of every table for the Learner's id, email, name and texts. A new table with Learner data fails that test until it is added there and here. The privacy page (`src/web/src/app/features/legal/privacy-text.ts`) tells Learners the same in all three languages, so change it too.

## Deleted

| Table | What it holds |
|---|---|
| `Accounts` | Email, display name, password hash, sign-in state |
| `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens` | Identity's extra account data; not used for Learners today |
| `RefreshTokens` | Sessions on all devices (token hashes) |
| `LevelProgress`, `TaskProgress` | Progress and points; the leaderboard is calculated from them |
| `TaskAttempts`, `AttemptLogs` | Every attempt with times, browser (user agent) and time zone |

Access tokens are checked against `Accounts` on every request, so they stop working at once too.

**Files:** none. Learners cannot upload anything; the `media` volume holds only images added by Curators and the Pipeline.

## Made anonymous

`TakedownRequests`: the Learner's id, message and contact are cleared. The report itself (Meme, reason, date) stays, because without it no Curator could show or remove the hidden Meme.

## What remains

- **`GradeCache`**: grades of free answers, shared by all Learners. A row has no link to a Learner, so it cannot be found and deleted for one. The answer itself is stored only as a hash, but `Feedback` and `Correction` come from the model and can repeat the Learner's words. Rows are deleted 90 days after they are created.
- **`AiUsage`**: model, tokens and cost of a call. No link to a Learner.
- **API log** (container output): `Refresh token reuse detected` contains the account id. It is a random id that leads nowhere after the deletion. SQL is logged without parameter values.
- **PostgreSQL log**: when two registrations with the same email collide, PostgreSQL can write the rejected email to its error log.
- **Web server log** (nginx): time, path, status and user agent, without IP addresses.
- **Reverse proxy and Cloudflare**: IP addresses and paths, if they keep access logs. This is set up outside this repository.
- **AI providers**: free answers are sent to the configured grading model without an account id. The provider's own retention applies. Traces (OTLP, Langfuse) carry no message content.
- **Memory of the running API**: rate-limit counters by account id and IP address, until they expire or the API restarts.
- **Reports sent without signing in** are not linked to an account. Their contact is cleared when a Curator decides.
- **Database backups**: a backup made before the deletion still contains the data. There are none at the time of writing.

## Not covered

Curator accounts are refused: their id is part of the review history of Memes (`Memes`, `MemeEdits`, `TakedownRequests.ResolvedBy`), and the migration service would create the configured Curator again.
