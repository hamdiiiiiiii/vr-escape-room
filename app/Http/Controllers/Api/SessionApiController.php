<?php

namespace App\Http\Controllers\Api;
use App\Services\AiAnalysisService;
use App\Models\SessionEvent;
use App\Services\AnswerCheckService;
use App\Services\AvatarService;
use App\Services\SquadService;
use App\Http\Controllers\Controller;
use App\Models\GameSession;
use App\Models\PuzzleResult;
use App\Models\Report;
use App\Services\ScoringService;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

class SessionApiController extends Controller
{
      public function __construct(private ScoringService $scoring, private AiAnalysisService $ai, private AvatarService $avatars, private SquadService $squads, private AnswerCheckService $answers)
    {
    }

    public function verifyCode(Request $request): JsonResponse
    {
        $data = $request->validate([
            'code' => ['required', 'string', 'regex:/^\d{6}$/'],
            // The room the player stands at (the pedestal in the lab hub). Optional for now.
            'roomId' => ['sometimes', 'nullable', 'integer'],
        ]);

        $session = GameSession::with('room', 'user')
            ->where('code', $data['code'])
            ->where('status', 'waiting')
            ->first();

        if (! $session) {
            return response()->json(['message' => 'Invalid code.'], 404);
        }

        if (now()->greaterThanOrEqualTo($session->expires_at)) {
            return response()->json(['message' => 'Code expired.'], 410);
        }

        // A code made for another room must not open this one, and is not used up.
        if (isset($data['roomId']) && (int) $data['roomId'] !== (int) $session->room_id) {
            return response()->json([
                'message' => 'This code is for a different room.',
                'expectedRoomId' => $session->room_id,
            ], 409);
        }

        // Single use: move to in_progress and clear the code
        $session->update([
            'status' => 'in_progress',
            'started_at' => now(),
            'code' => null,
        ]);

        $token = $session->user->createToken('session-'.$session->id)->plainTextToken;

        $room = $session->room->config ?? [];
        $room['roomId'] = $session->room->id;
        $room['name'] = $session->room->name;
        $room['timeLimitSeconds'] = $session->room->time_limit_seconds;

        $payload = [
            'sessionId' => $session->id,
            'token' => $token,
            'room' => $room,
            'player' => $this->avatars->playerPayload($session->user),   // public name + avatar look for the game
            'squad' => $this->squads->payload($session->user),            // 1 to 4 players, each with public name + look
        ];

        // Team rooms: tell Unity who is the host (the host creates the network room).
        if ($session->team_id !== null) {
            $payload['team'] = [
                'teamId' => $session->team_id,
                'isHost' => $session->team_id === $session->id,
                'size' => \App\Services\SessionService::TEAM_SIZE,
            ];
        }

        return response()->json($payload);
    }

    public function storeResult(Request $request, int $id): JsonResponse
    {
        $session = $this->ownedSession($request, $id);

        $data = $request->validate([
            'puzzleId' => ['required', 'string', 'max:64'],
            'conceptTag' => ['required', 'string', 'max:100'],
            'solved' => ['required', 'boolean'],
            'attempts' => ['required', 'integer', 'min:1', 'max:3'],
            'timeSeconds' => ['required', 'integer', 'min:0', 'max:86400'],
            'hintsUsed' => ['required', 'integer', 'min:0', 'max:2'],
            // The player's final answer. When present, the server checks it and decides "solved".
            'answer' => ['sometimes', 'nullable', function ($attribute, $value, $fail) {
                if ((! is_scalar($value) && ! is_array($value)) || mb_strlen(json_encode($value)) > 200) {
                    $fail('The answer must be short text, a number or a small object.');
                }
            }],
            // Optional: the wrong answers the player tried (at most 3).
            // Each is a short string, a number, or a small object.
            'wrongAnswers' => ['sometimes', 'nullable', 'array', 'max:3'],
            'wrongAnswers.*' => [function ($attribute, $value, $fail) {
                if (! is_scalar($value) && ! is_array($value)) {
                    $fail('Each wrong answer must be text, a number or an object.');
                } elseif (mb_strlen(json_encode($value)) > 200) {
                    $fail('A wrong answer is too long (200 characters at most).');
                }
            }],
        ]);

        if ($session->status !== 'in_progress') {
            return response()->json(['message' => 'Session is not in progress.'], 409);
        }

        $solved = (bool) $data['solved'];
        $verified = false;
        $puzzle = $this->answers->findPuzzle($session, $data['puzzleId']);

        if ($this->answers->hasKey($puzzle)) {
            if (array_key_exists('answer', $data) && $data['answer'] !== null) {
                // The server's verdict replaces whatever the game claimed.
                $solved = $this->answers->isCorrect($puzzle, $data['answer']);
                $verified = true;
            } elseif (config('bughunt.require_answer')) {
                return response()->json(['message' => 'This puzzle needs the player\'s answer so the server can check it.'], 422);
            }
        }

        $score = $this->scoring->puzzleScore(
            $solved,
            (int) $data['attempts'],
            (int) $data['hintsUsed']
        );

        // updateOrCreate makes retries safe: the same puzzle is never stored twice
        PuzzleResult::updateOrCreate(
            ['game_session_id' => $session->id, 'puzzle_id' => $data['puzzleId']],
            [
                'concept_tag' => $data['conceptTag'],
                'solved' => $solved,
                'verified' => $verified,
                'attempts' => $data['attempts'],
                'time_seconds' => $data['timeSeconds'],
                'hints_used' => $data['hintsUsed'],
                'wrong_answers' => $data['wrongAnswers'] ?? null,
                'score' => $score,
            ]
        );

        SessionEvent::record($session, 'answer_checked', $data['puzzleId'], [
            'solved' => $solved, 'verified' => $verified, 'attempts' => (int) $data['attempts'], 'score' => $score,
        ]);

        return response()->json([
            'puzzleId' => $data['puzzleId'],
            'score' => $score,
            'solved' => $solved,
            'verified' => $verified,
        ], 201);
    }

    public function endSession(Request $request, int $id): JsonResponse
    {
        $session = $this->ownedSession($request, $id);

        $data = $request->validate([
            'reason' => ['required', 'in:escaped,timed_out'],
        ]);

        if ($session->status !== 'in_progress') {
            return response()->json(['message' => 'Session is not in progress.'], 409);
        }

        SessionEvent::record($session, 'session_ended', null, ['reason' => $data['reason']]);

        $results = PuzzleResult::where('game_session_id', $session->id)->get()->keyBy('puzzle_id');

        $rows = $results->map(fn ($r) => [
            'concept_tag' => $r->concept_tag,
            'score' => $r->score,
        ])->values()->all();

        // Puzzles the player never reached count as 0
        foreach ($session->room->config['puzzles'] ?? [] as $puzzle) {
            if (! $results->has($puzzle['id'])) {
                $rows[] = [
                    'concept_tag' => $puzzle['conceptTag'] ?? 'unknown',
                    'score' => 0,
                ];
            }
        }

        $summary = $this->scoring->summarize($rows);
        $totalTime = $session->started_at
            ? max(0, (int) $session->started_at->diffInSeconds(now()))
            : 0;

        DB::transaction(function () use ($session, $data, $summary, $totalTime) {
            $session->update([
                'status' => 'finished',
                'end_reason' => $data['reason'],
                'ended_at' => now(),
            ]);
        



            Report::updateOrCreate(
                ['game_session_id' => $session->id],
                [
                    'total_time_seconds' => $totalTime,
                    'session_score' => $summary['session_score'],
                    'level' => $summary['level'],
                    'concept_scores' => $summary['concept_scores'],
                    'ai_analysis' => null,
                ]
            );
        });

                // AI analysis is optional: any failure leaves ai_analysis null
        try {
            $analysis = $this->ai->analyze([
                'sessionScore' => $summary['session_score'],
                'level' => $summary['level'],
                'endReason' => $data['reason'],
                'concepts' => collect($summary['concept_scores'])
                    ->map(fn ($score, $tag) => ['conceptTag' => $tag, 'score' => $score])
                    ->values()->all(),
                'puzzles' => $results->map(fn ($r) => [
                    'conceptTag' => $r->concept_tag,
                    'solved' => (bool) $r->solved,
                    'attempts' => $r->attempts,
                    'hintsUsed' => $r->hints_used,
                    'timeSeconds' => $r->time_seconds,
                ])->values()->all(),
            ]);

            if ($analysis) {
                Report::where('game_session_id', $session->id)->update(['ai_analysis' => json_encode($analysis)]);
            }
        } catch (\Throwable $e) {
            // never block ending the session
        }

        // The token was only for this session, so it is no longer needed
        $request->user()->currentAccessToken()->delete();

        return response()->json([
            'sessionId' => $session->id,
            'status' => 'finished',
            'endReason' => $data['reason'],
            'totalTimeSeconds' => $totalTime,
            'sessionScore' => $summary['session_score'],
            'level' => $summary['level'],
            'conceptScores' => $summary['concept_scores'],
        ]);
    }

    /**
     * 404 if the session does not exist, 403 if it is not this token's session.
     */
    private function ownedSession(Request $request, int $id): GameSession
    {
        $session = GameSession::with('room')->find($id);

        abort_if($session === null, 404, 'Session not found.');

        $user = $request->user();
        $sameUser = $session->user_id === $user->id;
        $sameToken = $user->currentAccessToken()?->name === 'session-'.$session->id;

        abort_unless($sameUser && $sameToken, 403, 'This token is not for this session.');

        return $session;
    }
}