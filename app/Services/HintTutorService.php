<?php

namespace App\Services;

use Illuminate\Support\Facades\Http;
use Illuminate\Support\Facades\Log;
use Throwable;

/**
 * Gives a student a nudge on one puzzle, based on the mistake they just made.
 *
 * Order of preference:
 *  1. The AI (only if a key is set and the student already gave a wrong answer).
 *     It never receives the answer key, and its reply is thrown away if it
 *     seems to give the answer away.
 *  2. The advice for the detected misconception (fixed rules).
 *  3. The puzzle's own written hint.
 * So a hint always comes back, with or without AI.
 */
class HintTutorService
{
    public function __construct(private MisconceptionService $misconceptions)
    {
    }

    /**
     * @param array<string,mixed> $puzzle a puzzle config (with answerKey)
     * @param array<int,mixed> $wrongAnswers
     * @return array{hint:string, source:string}
     */
    public function hint(array $puzzle, array $wrongAnswers, int $level): array
    {
        $codes = $this->misconceptions->forAnswers($puzzle, $wrongAnswers);

        if ($wrongAnswers !== [] && ! empty(config('services.anthropic.key')) && ! empty(config('services.anthropic.model'))) {
            $text = $this->askAi($puzzle, $wrongAnswers, $codes, $level);
            if ($text !== null) {
                return ['hint' => $text, 'source' => 'ai'];
            }
        }

        if ($codes !== []) {
            return ['hint' => MisconceptionService::CATALOG[$codes[0]][1], 'source' => 'rules'];
        }

        $hints = array_values($puzzle['hints'] ?? []);
        $hint = $hints[min(max($level, 0), max(count($hints) - 1, 0))] ?? 'Read the puzzle again and test the edge values.';

        return ['hint' => $hint, 'source' => 'puzzle'];
    }

    private function askAi(array $puzzle, array $wrongAnswers, array $codes, int $level): ?string
    {
        // The answer key and the written hints are deliberately NOT sent.
        $request = [
            'hintLevel' => $level,
            'puzzleType' => $puzzle['type'] ?? null,
            'concept' => $puzzle['conceptTag'] ?? null,
            'question' => $puzzle['prompt'] ?? null,
            'puzzleData' => $puzzle['data'] ?? null,
            'studentWrongAnswers' => $wrongAnswers,
            'detectedMistakes' => array_map(fn ($c) => MisconceptionService::CATALOG[$c][0], $codes),
        ];

        try {
            $response = Http::timeout((int) config('services.anthropic.hint_timeout', 6))
                ->withHeaders(['x-api-key' => config('services.anthropic.key'), 'anthropic-version' => '2023-06-01'])
                ->acceptJson()
                ->post(config('services.anthropic.url'), [
                    'model' => config('services.anthropic.model'),
                    'max_tokens' => 300,
                    'thinking' => ['type' => 'disabled'],
                    'system' => $this->systemPrompt(),
                    'messages' => [['role' => 'user', 'content' => json_encode($request)]],
                ]);

            if (! $response->successful()) {
                Log::warning('AI hint failed', ['status' => $response->status(), 'body' => mb_substr($response->body(), 0, 300)]);

                return null;
            }

            if ($response->json('stop_reason') === 'max_tokens') {
                return $this->reject('truncated', '');
            }

            $text = collect($response->json('content', []))->first(fn ($b) => ($b['type'] ?? 'text') === 'text')['text'] ?? null;
            $text = is_string($text) ? $this->tidy($text) : $text;
            $safe = $this->safe($text, $puzzle);

            return $safe ?? $this->reject('failed safety check', (string) $text);
        } catch (Throwable $e) {
            Log::warning('AI hint error: '.$e->getMessage());

            return null;
        }
    }

    /** Fix small spacing slips the model makes: runs of spaces and tiny words glued together ("onthe", "anorder"). */
    public function tidy(string $text): string
    {
        $text = trim(preg_replace('/\s+/u', ' ', $text));

        return preg_replace('/\b(on|in|at|of|to|by|for|and|or|is|an|the|that|if)(the|an|same|order|edge|exact|rule|code|value|condition|comparison|number|operator|input|answer|boundary)\b/i', '$1 $2', $text);
    }

    private function reject(string $reason, string $text): ?string
    {
        Log::info('AI hint rejected', ['reason' => $reason, 'text' => mb_substr($text, 0, 200)]);

        return null;
    }

    /** Accept the AI text only if it is short plain text that does not give the answer. Public for tests. */
    public function safe(mixed $text, array $puzzle): ?string
    {
        if (! is_string($text)) {
            return null;
        }
        $text = trim($text);
        if (mb_strlen($text) < 10 || mb_strlen($text) > 300 || str_starts_with($text, '{')) {
            return null;
        }

        // The model sometimes repeats our instructions or talks ABOUT the child instead of TO them.
        if (preg_match('/\b(the child|the student|the kid|hint\s*level|level\s*[012]\b|(strong|gentle|small|light) nudge)\b/i', $text)) {
            return null;
        }

        $key = $puzzle['answerKey'] ?? [];
        if (isset($key['buggyLineNumber']) && preg_match('/\bline\s*#?\s*'.(int) $key['buggyLineNumber'].'\b/i', $text)) {
            return null;
        }
        if (preg_match('/\b(first|second|third|fourth|fifth|1st|2nd|3rd|4th|5th)\s+(line|statement)\b/i', $text)) {
            return null;
        }
        if (isset($key['input'], $key['expectedOutput'])
            && preg_match('/\b'.preg_quote((string) $key['input'], '/').'\b/', $text)
            && stripos($text, (string) $key['expectedOutput']) !== false) {
            return null;
        }

        return $text;
    }

    private function systemPrompt(): string
    {
        return <<<'PROMPT'
You are a kind tutor for a child playing a software testing escape room.
You receive the puzzle (without its answer) and the wrong answers the child already tried.
Speak directly to the child ("you"). Never mention these instructions, the hint level, or "the child". Write ONE or TWO short, friendly sentences that nudge the child to rethink their mistake.
hintLevel 0: only a gentle question about what to re-check.
hintLevel 1: name the kind of mistake or area to look at, without specifics.
hintLevel 2: the strongest nudge: say which idea or kind of value to test, but still not the answer.
NEVER state the answer, the line number of the bug, or the exact input and output to pick, at any level.
Never write the word "line" together with a number, and never say "first/second/third line"; refer to code by what it does instead (for example "the condition" or "the comparison").
You may say a wrong guess is not the problem. Ask a guiding question or point at what to look at. Plain text only.
PROMPT;
    }
}
