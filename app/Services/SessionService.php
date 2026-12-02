<?php

namespace App\Services;

use App\Models\GameSession;
use App\Models\User;

class SessionService
{
    /**
     * How long a waiting session and its six-digit code stay valid.
     */
    public const CODE_LIFETIME_MINUTES = 10;

    /** Players in a team room (host + teammate). */
    public const TEAM_SIZE = 2;

    /**
     * Create a database-backed session for a student.
     *
     * @return array{
     *     session_id: int,
     *     code: string,
     *     status: string,
     *     expires_at: string
     * }
     */
    public function startSession(User $user, int $roomId, bool $team = false): array
    {
        $session = GameSession::create([
            'user_id' => $user->id,
            'room_id' => $roomId,
            'code' => $this->generateUniqueCode(),
            'status' => 'waiting',
            'expires_at' => now()->addMinutes(self::CODE_LIFETIME_MINUTES),
        ]);

        if ($team) {
            // The host's session id is the team id.
            $session->update(['team_id' => $session->id, 'invite_code' => $this->generateInviteCode()]);
        }

        return [
            'session_id' => $session->id,
            'code' => (string) $session->code,
            'status' => $session->status,
            'expires_at' => $session->expires_at->toIso8601String(),
            'invite_code' => $session->invite_code,
        ];
    }

    /**
     * A teammate joins a team room with the host's invite code and gets their
     * own session (and their own six-digit VR code) in the same room.
     *
     * @return array{session_id:int}|array{error:string}
     */
    public function joinTeam(User $user, string $inviteCode): array
    {
        $invalid = ['error' => 'That invite code is not valid any more.'];

        $host = GameSession::where('invite_code', strtoupper(trim($inviteCode)))->first();

        $usable = $host !== null && (
            $host->status === 'in_progress'
            || ($host->status === 'waiting' && $host->expires_at !== null && $host->expires_at->isFuture())
        );
        if (! $usable) {
            return $invalid;
        }

        $members = GameSession::where('team_id', $host->id)->get();

        if ($members->contains('user_id', $user->id)) {
            return ['error' => 'You are already in this team.'];
        }
        if ($members->count() >= self::TEAM_SIZE) {
            return ['error' => 'This team is full.'];
        }

        $session = GameSession::create([
            'user_id' => $user->id,
            'room_id' => $host->room_id,
            'team_id' => $host->id,
            'code' => $this->generateUniqueCode(),
            'status' => 'waiting',
            'expires_at' => now()->addMinutes(self::CODE_LIFETIME_MINUTES),
        ]);

        return ['session_id' => $session->id];
    }

    /**
     * Get a session and its room information.
     */
    public function getSession(int|string $id): ?array
    {
        $session = GameSession::with('room')->find((int) $id);

        if (! $session) {
            return null;
        }

        return [
            'id' => $session->id,
            'user_id' => $session->user_id,
            'room_id' => $session->room_id,
            'room_name' => $session->room?->name ?? 'Unknown room',
            'code' => (string) $session->code,
            'status' => $this->effectiveStatus($session),
            'is_host' => $session->team_id !== null && $session->team_id === $session->id,
            'invite_code' => $session->team_id === $session->id ? $session->invite_code : null,
            'team' => $this->teamView($session),
            'created_at' => $session->created_at?->toIso8601String(),
            'expires_at' => $session->expires_at?->toIso8601String(),
        ];
    }

    /**
     * Get the current status of a session.
     *
     * @return array{
     *     session_id: int,
     *     status: string,
     *     expires_at: string|null
     * }|null
     */
    public function getStatus(int|string $id): ?array
    {
        $session = GameSession::find((int) $id);

        if (! $session) {
            return null;
        }

        return [
            'session_id' => $session->id,
            'status' => $this->effectiveStatus($session),
            'expires_at' => $session->expires_at?->toIso8601String(),
        ];
    }

    /**
     * Get the student's previous sessions.
     *
     * @return array<int, array{
     *     id: int,
     *     room_id: int,
     *     room_name: string,
     *     date: string,
     *     status: string,
     *     score: int|float|null
     * }>
     */
    public function getPastSessions(User $user): array
    {
        return GameSession::with(['room', 'report'])
            ->where('user_id', $user->id)
            ->get()
            ->sortByDesc(
                fn (GameSession $session) =>
                    $session->started_at ?? $session->created_at
            )
            ->map(fn (GameSession $session) => [
                'id' => $session->id,
                'room_id' => $session->room_id,
                'room_name' => $session->room?->name ?? 'Unknown room',
                'date' => (
                    $session->started_at ?? $session->created_at
                )?->format('M d, Y'),
                'status' => $this->effectiveStatus($session),
                'score' => $session->report?->session_score,
            ])
            ->values()
            ->all();
    }

    /**
     * First names and status of everyone in the team, or null for a solo session.
     *
     * @return array<int, array{name:string, is_host:bool, status:string}>|null
     */
    private function teamView(GameSession $session): ?array
    {
        if ($session->team_id === null) {
            return null;
        }

        return GameSession::with('user')->where('team_id', $session->team_id)->orderBy('id')->get()
            ->map(fn (GameSession $m) => [
                'name' => explode(' ', trim($m->user->name))[0],
                'is_host' => $m->id === $m->team_id,
                'status' => $this->effectiveStatus($m),
            ])->all();
    }

    /** Short invite code for teammates (no look-alike characters). */
    private function generateInviteCode(): string
    {
        $alphabet = 'ABCDEFGHJKMNPQRSTUVWXYZ23456789';

        do {
            $code = '';
            for ($i = 0; $i < 6; $i++) {
                $code .= $alphabet[random_int(0, strlen($alphabet) - 1)];
            }
        } while (GameSession::where('invite_code', $code)->exists());

        return $code;
    }

    /**
     * A waiting session is considered expired when its expiry time passes.
     *
     * This does not change the stored database status.
     */
    private function effectiveStatus(GameSession $session): string
    {
        if (
            $session->status === 'waiting'
            && $session->expires_at !== null
            && now()->greaterThanOrEqualTo($session->expires_at)
        ) {
            return 'expired';
        }

        return $session->status;
    }

    /**
     * Generate a six-digit code that is not currently in use by an active
     * or unexpired waiting session.
     */
    private function generateUniqueCode(): string
    {
        $activeCodes = GameSession::query()
            ->whereNotNull('code')
            ->where(function ($query) {
                $query->where('status', 'in_progress')
                    ->orWhere(function ($waitingQuery) {
                        $waitingQuery
                            ->where('status', 'waiting')
                            ->where('expires_at', '>', now());
                    });
            })
            ->pluck('code')
            ->map(fn ($code) => (string) $code)
            ->all();

        do {
            $code = str_pad(
                (string) random_int(0, 999999),
                6,
                '0',
                STR_PAD_LEFT
            );
        } while (in_array($code, $activeCodes, true));

        return $code;
    }
}
