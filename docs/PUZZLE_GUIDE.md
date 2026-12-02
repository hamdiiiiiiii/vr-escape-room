# BugHunt VR: how to write puzzles for your room

Each room has one owner. The owner writes the puzzles for that room (3 or 4 per room). Puzzles are written as JSON in a content pack, like `content/demo-room.json`.

## Rooms and the testing concept each one teaches
| # | Room | Concept tag (copy exactly) | Teaches |
|---|---|---|---|
| 1 | Haunted house | `Bug Spotting` | What a bug is, and finding the faulty line in code or behaviour |
| 2 | Spaceship | `Boundary Testing` | Testing at the edge of a rule (9, 10, 11 for "10 or higher") |
| 3 | Sinking submarine | `Equivalence Partitioning` | Splitting inputs into groups and testing one from each, because tests are limited |
| 4 | Haunted hospital / morgue | `Negative Testing` | Trying invalid input the system should reject (age -5, empty field, letters) |
| 5 | Pharaoh's tomb | `Test Process` | The order of testing (plan, design, run, report) and writing a clear bug report |

Use the tag exactly as written. The learner model and the recommender group results by this tag, so a different spelling makes a different concept.

## Rules for every puzzle
- Aimed at ages 13 to 15: short story, simple words, small code (5 to 8 lines).
- Exactly one correct answer.
- Exactly two hints. Hint 1 is a gentle question. Hint 2 points at what to look at, but neither hint states the answer.
- A short `explanation` shown after the puzzle: why the answer is right.
- Every puzzle in the room fits the room's theme and uses the room's concept tag.
- `id` is unique in the room, for example `sub-eq-01`.

## Format 1: observation (find the buggy line)
```json
{
  "id": "house-bug-01",
  "type": "observation",
  "conceptTag": "Bug Spotting",
  "prompt": "The portrait says: 'Add the two numbers.' Which line has the bug?",
  "data": { "codeSnippet": [
    { "lineNumber": 1, "text": "def add(a, b):" },
    { "lineNumber": 2, "text": "    return a - b" }
  ] },
  "hints": ["Read what the portrait says the function should do.", "Compare the operator with the word 'add'."],
  "answerKey": { "buggyLineNumber": 2 },
  "explanation": "Line 2 subtracts, but the function must add."
}
```

## Format 2: assembly (build a test case)
```json
{
  "id": "space-asm-01",
  "type": "assembly",
  "conceptTag": "Boundary Testing",
  "prompt": "Build the boundary test for the rule '10 or higher unlocks'.",
  "data": { "options": { "inputs": [5, 10, 20], "expectedOutputs": ["LOCKED", "UNLOCK"] } },
  "hints": ["Test the exact number where the rule changes.", "10 counts as 'or higher'."],
  "answerKey": { "input": 10, "expectedOutput": "UNLOCK" },
  "explanation": "10 is the edge, and the rule says it unlocks."
}
```

Other puzzle types (ordering, knowledge, collaboration) are not in the server yet. If your room needs one, tell Hatem first so the format is agreed and the server can check it.

## Room file
```json
{
  "roomId": 3,
  "name": "The Sinking Submarine",
  "description": "One sentence about the story.",
  "timeLimitSeconds": 900,
  "puzzleOrder": ["sub-eq-01", "sub-asm-02"],
  "puzzles": [ ... ]
}
```
`puzzleOrder` lists every puzzle `id` once, in play order.

## Before you send it (checklist)
- [ ] The tag is copied exactly from the table.
- [ ] One correct answer; the answer key matches it.
- [ ] Two hints that do not give the answer away.
- [ ] Explanation is one or two sentences.
- [ ] JSON is valid (paste it into a JSON checker).
- [ ] Hand the file to Hatem. The content test `php artisan test --filter=ContentPack` checks the format.
