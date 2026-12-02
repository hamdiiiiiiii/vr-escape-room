# BugHunt VR: API contract for Unity

Base URL: `https://<server>/api`. All bodies and replies are JSON (`Accept: application/json`, `Content-Type: application/json`).
After `verify-code`, send `Authorization: Bearer <token>` on every call. The token works for that one session only and is deleted when the session ends.

## Flow in one picture
1. Student starts a room on the web and gets a 6-digit code (valid 10 minutes, single use).
2. In the lab hub the student walks to the pedestal of that room and types the code.
3. Unity calls `verify-code` (with the pedestal's `roomId`) and receives the token and the room config.
4. For each puzzle: the student answers up to 3 times. If stuck, Unity calls `hint`. When the puzzle is done (solved or out of attempts), Unity calls `results`.
5. When the player escapes or time runs out, Unity calls `end` and shows the returned score.

## 1. POST /sessions/verify-code (no token, 10 calls per minute)
Request
```json
{ "code": "004211", "roomId": 1 }
```
`roomId` is the room of the pedestal. It is optional for now, but Unity should always send it. If it is sent and the code was made for another room, the server answers 409 and the code stays usable.

Reply 200
```json
{
  "sessionId": 42,
  "token": "1|abc...",
  "room": {
    "roomId": 1, "name": "The Boundary Maze", "timeLimitSeconds": 900,
    "puzzleOrder": ["puzzle-obs-01", "puzzle-asm-02"],
    "puzzles": [{
      "id": "puzzle-obs-01", "type": "observation", "conceptTag": "Boundary Testing",
      "prompt": "...", "data": { "codeSnippet": "..." },
      "hints": ["...", "..."],
      "answerKey": { "buggyLineNumber": 3 },
      "explanation": "..."
    }]
  }
}
```
The whole room config is sent, **including `answerKey`**, so Unity can mark answers instantly without a server call. Do not show `answerKey` or `hints` to the player on screen. `answerKey` is `{buggyLineNumber}` for observation puzzles and `{input, expectedOutput}` for assembly puzzles.

Errors: 404 invalid code, 410 code expired, 409 code is for a different room (`expectedRoomId` in the reply), 422 bad format, 429 too many tries.

## 2. POST /sessions/{id}/hint (token, 30 calls per minute)
Call this when the player presses the hint button. Show the returned text in the hint panel.

Request
```json
{ "puzzleId": "puzzle-obs-01", "level": 0, "wrongAnswers": [3, 5] }
```
- `level`: 0 for the first hint of this puzzle, 1 for the second. Nothing else is accepted. This matches `hintsUsed`, which is at most 2.
- `wrongAnswers`: what the player already tried on this puzzle, at most 3 items, each short text, a number or a small object (200 characters at most when written as JSON). Send `[]` or leave it out if there are none yet.

Reply 200
```json
{ "hint": "Look at the comparison: does it treat exactly 100 like the rule does?", "source": "ai" }
```
`source` is `ai`, `rules` (advice for the detected mistake) or `puzzle` (the written hint). Show `hint` the same way for all three. A hint always comes back; the AI is only used when there is at least one wrong answer.

Important for Unity:
- The call can take about 2 seconds (the server waits at most 6 seconds for the AI). Show "thinking..." and set the Unity request timeout to **8 seconds**. If it still times out, show the puzzle's own `hints[level]` from the room config.
- This call does **not** change the score. Unity counts hints itself and reports `hintsUsed` in `results`.

Errors: 403 token is not for this session, 404 session or puzzle not found, 409 session not in progress, 422 bad body, 429 too many calls.

## 3. POST /sessions/{id}/results (token)
Send once per puzzle, when it is finished. Sending the same `puzzleId` again replaces the first one, so a retry is safe.

Request
```json
{
  "puzzleId": "puzzle-obs-01", "conceptTag": "Boundary Testing",
  "solved": true, "attempts": 2, "timeSeconds": 74, "hintsUsed": 1,
  "wrongAnswers": [5]
}
```
- `attempts` 1 to 3. `hintsUsed` 0 to 2. `timeSeconds` 0 or more.
- `answer` (recommended): the player's final answer. The server checks it against the answer key and decides `solved` itself, so a modified game cannot cheat. Observation puzzles: the line number (`3`) or `{"buggyLineNumber": 3}`. Assembly puzzles: `{"input": 10, "expectedOutput": "UNLOCK"}`.
- `wrongAnswers` is optional, at most 3, same format as in `hint`. Send every wrong answer the player tried. It feeds the mistake advice and the learner model.

Reply 201: `{ "puzzleId": "puzzle-obs-01", "score": 35, "solved": true, "verified": true }`. `solved` is the server's verdict when `answer` was sent.
The server computes the score: attempt 1 = 100, attempt 2 = 70, attempt 3 = 40, unsolved = 0, and one or more hints halve it. Unity should show this number, not compute its own.

Errors: 403, 404, 409 (session not in progress), 422.

## 4. POST /sessions/{id}/end (token)
Request
```json
{ "reason": "escaped" }
```
`reason` is `escaped` or `timed_out`. Puzzles never reached count as 0.

Reply 200
```json
{
  "sessionId": 42, "status": "finished", "endReason": "escaped",
  "totalTimeSeconds": 640, "sessionScore": 62, "level": "Proficient",
  "conceptScores": { "Boundary Testing": 62 }
}
```
The token stops working after this call. The report with AI analysis appears on the web dashboard a few seconds later; Unity does not need it.

Errors: 403, 404, 409, 422.

## Rules Unity must follow
1. Always send `roomId` in `verify-code`.
2. Send `wrongAnswers` in both `hint` and `results`.
3. One `results` call per puzzle, one `end` call per session.
4. Never display `answerKey`.
5. If the network fails, retry `results` and `end` (they are safe to repeat) and keep playing; use the written `hints` if `hint` fails.

## 5. Team rooms (2 players)
Every player has their **own session, token, code, results and report**, so calls 1 to 4 work for each player exactly as above. Teams only add three things.

**How a team starts (web, not Unity).** The host presses "Start as a team of 2" on the web and gets an invite code (6 characters). The teammate logs in on the web, types the invite code under "Join a team", and gets their own 6-digit VR code for the same room. Both then type their own code at the pedestal.

**verify-code reply** has an extra block for team rooms (it is missing for solo rooms):
```json
"team": { "teamId": 42, "isHost": true, "size": 2 }
```
The host's Unity creates the network room (Unity Relay). The teammate's Unity joins it.

**GET /sessions/{id}/team** (token) returns who is in the team and the relay code once the host has stored it:
```json
{ "teamId": 42, "isHost": false, "size": 2, "relayCode": "ABC123",
  "players": [ { "playerNumber": 1, "firstName": "Sara", "isHost": true, "status": "in_progress" },
               { "playerNumber": 2, "firstName": "Omar", "isHost": false, "status": "in_progress" } ] }
```
Only first names are returned. `relayCode` is `null` until the host sets it; the teammate polls this call every 2 seconds until it appears.

**PUT /sessions/{id}/team/relay-code** (token, host only)
```json
{ "relayCode": "ABC123" }
```
Letters, digits, `_` and `-`, 64 characters at most. Errors: 403 not the host, 404 not a team session, 409 session not in progress, 422 bad code.

**Ending.** Each player calls `end` for their own session. One player ending does not end the other's session, and each gets their own score and report. If the host leaves early, the teammate can keep playing and ends normally.
