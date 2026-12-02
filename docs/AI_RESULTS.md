# BugHunt VR: AI evaluation results (simulation)

Produced on 2026-12-02 with the commands in `docs/AI_EVALUATION.md`. Raw output is in `docs/results/`.
These are **simulations**: they show the mechanism works if students learn the way we assume. They are not proof that real students learn more. Real evidence needs the pilot.

## 1. Learner model predicts better than a running average (`learner:simulate`)
500 simulated students, 12 puzzles each, seed 42. Brier score (lower is better):

| | Learner model | Baseline (student's average so far) |
|---|---|---|
| Overall Brier | **0.171** | 0.226 |
| Prediction accuracy at puzzle 12 | **83.0%** | 76.2% |

The model's Brier score is about 24% lower overall, and it improves as it sees more puzzles (0.233 at puzzle 1 down to about 0.13 by puzzle 9).
Its mastery estimate separates students who know a concept from those who do not at puzzle 12: 0.96 against 0.31.

## 2. Adaptive puzzle choice teaches more concepts (`learner:evaluate`)
1000 simulated students, 4 concepts, 12 puzzles each, seed 7.

| Policy | Concepts known at end | Students who know all | Puzzles spent on known concepts |
|---|---|---|---|
| fixed order | 52.4% | 7.3% | 34.6% |
| random order | 49.7% | 5.4% | 37.3% |
| **adaptive (ours)** | **56.8%** | **12.7%** | **23.9%** |

- Adaptive minus fixed: +4.4 points of concepts known (95% CI +2.6 to +6.2).
- Adaptive minus random: +7.1 points (95% CI +5.3 to +8.9).
- Adaptive wastes about a third fewer puzzles on concepts the student already knows (23.9% against 34.6% for fixed).

## 3. Pilot export (`evaluation:export`)
Only the 5 seeded demo students exist, with 20 results and no recorded wrong answers, so these figures are **not usable** as evidence (the demo data gives an average gain of -10.0 points, which says nothing about learning). Re-run after the pilot with real students.

## Still to measure with real students
Pre/post test gain, survey scores, the share of AI-written puzzles that instructors approve, and how often hints came from the AI versus the fallback.
