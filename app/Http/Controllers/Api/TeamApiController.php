<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\GameSession;
use App\Services\SessionService;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

/**
 * Team rooms (session token, like the other game calls).
 *
 * GET /api/sessions/{id}/team              who is in my team, and the host's relay code
 * PUT /api/sessions/{id}/team/relay-code   the host stores the Unity Relay join code so the teammate can fetch it
 */
class TeamApiController extends Controller
{
    public function show(Request $request, int $id): JsonResponse
    {
        $session = $this->ownedTeamSession($request, $id);

        $members = GameSession::with('user')->where('team_id', $session->team_id)->orderBy('id')->get();
        $host = $members->firstWhere('id', $session->team_id);

        return response()->json([
            'teamId' => $session->team_id,
            'isHost' => $session->id === $session->team_id,
            'size' => SessionService::TEAM_SIZE,
            'relayCode' => $host?->relay_code,
            'players' => $members->values()->map(fn (GameSession $m, int $i) => [
                'playerNumber' => $i + 1,
                'firstName' => explode(' ', trim($m->user->name))[0],
                'isHost' => $m->id === $m->team_id,
                'status' => $m->status,
            ])->all(),
        ]);
    }

    public function setRelayCode(Request $request, int $id): JsonResponse
    {
        $session = $this->ownedTeamSession($request, $id);

        abort_unless($session->id === $session->team_id, 403, 'Only the host can set the relay code.');

        $data = $request->validate(['relayCode' => ['required', 'string', 'max:64', 'regex:/^[A-Za-z0-9_-]+$/']]);

        $session->update(['relay_code' => $data['relayCode']]);

        return response()->json(['relayCode' => $session->relay_code]);
    }

    /** 404 if missing or not a team session, 403 if the token is not for this session, 409 if it is not running. */
    private function ownedTeamSession(Request $request, int $id): GameSession
    {
        $session = GameSession::find($id);
        abort_if($session === null, 404, 'Session not found.');

        $user = $request->user();
        abort_unless($session->user_id === $user->id && $user->currentAccessToken()?->name === 'session-'.$session->id, 403, 'This token is not for this session.');
        abort_if($session->team_id === null, 404, 'This is not a team session.');
        abort_unless($session->status === 'in_progress', 409, 'This session is not in progress.');

        return $session;
    }
}
