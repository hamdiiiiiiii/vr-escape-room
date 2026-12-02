<?php

namespace Tests\Feature;

use App\Models\GameSession;
use App\Models\PuzzleResult;
use App\Models\Room;
use App\Models\User;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Tests\TestCase;

class TeamSessionTest extends TestCase
{
    use RefreshDatabase;

    private Room $room;

    protected function setUp(): void
    {
        parent::setUp();

        // keep these tests offline: no AI call when a session ends
        config(['services.anthropic.key' => null]);

        $this->room = Room::create([
            'name' => 'Team Room',
            'time_limit_seconds' => 600,
            'config' => ['puzzles' => [['id' => 'p1', 'conceptTag' => 'Boundary Testing']]],
        ]);
    }

    private function student(string $name = 'Sara Ali'): User
    {
        return User::factory()->create(['role' => 'student', 'name' => $name]);
    }

    private function startTeam(User $host): GameSession
    {
        $this->actingAs($host)->post(route('student.start-room.create', $this->room->id), ['team' => 1])->assertRedirect();

        return GameSession::where('user_id', $host->id)->latest('id')->firstOrFail();
    }

    /**
     * Build a team without the web login, so API tests can use bearer tokens
     * (a web actingAs() in the same test would override the token).
     *
     * @return array{0: GameSession, 1: GameSession}
     */
    private function teamOfTwo(User $host, User $mate): array
    {
        $service = app(\App\Services\SessionService::class);
        $started = $service->startSession($host, $this->room->id, true);
        $team = GameSession::findOrFail($started['session_id']);
        $joined = $service->joinTeam($mate, $team->invite_code);

        return [$team, GameSession::findOrFail($joined['session_id'])];
    }

    /** Call the API as one headset. Inside one test Laravel would otherwise keep the first token's user. */
    private function api(string $token): static
    {
        $this->app['auth']->forgetGuards();

        return $this->withToken($token);
    }

    private function join(User $user, string $code)
    {
        return $this->actingAs($user)->post(route('student.team.join'), ['invite_code' => $code]);
    }

    /** Run the VR code step for a session and return the reply. */
    private function verify(GameSession $session)
    {
        return $this->postJson('/api/sessions/verify-code', ['code' => $session->fresh()->code, 'roomId' => $this->room->id]);
    }

    public function test_team_start_makes_a_team_with_an_invite_code_and_solo_does_not(): void
    {
        $host = $this->student();
        $team = $this->startTeam($host);

        $this->assertSame($team->id, $team->team_id);
        $this->assertSame(6, strlen($team->invite_code));

        $solo = $this->student('Omar Hassan');
        $this->actingAs($solo)->post(route('student.start-room.create', $this->room->id))->assertRedirect();
        $soloSession = GameSession::where('user_id', $solo->id)->firstOrFail();
        $this->assertNull($soloSession->team_id);
        $this->assertNull($soloSession->invite_code);
    }

    public function test_teammate_joins_with_the_invite_code_and_gets_their_own_code(): void
    {
        $host = $this->student();
        $team = $this->startTeam($host);
        $mate = $this->student('Omar Hassan');

        $this->join($mate, strtolower($team->invite_code))->assertRedirect();

        $second = GameSession::where('user_id', $mate->id)->firstOrFail();
        $this->assertSame($team->id, $second->team_id);
        $this->assertSame($this->room->id, $second->room_id);
        $this->assertSame('waiting', $second->status);
        $this->assertNotSame($team->code, $second->code);
        $this->assertNull($second->invite_code);
    }

    public function test_join_rules(): void
    {
        $host = $this->student();
        $team = $this->startTeam($host);

        // wrong code
        $this->join($this->student('A One'), 'ZZZZZZ')->assertSessionHasErrors('invite_code');
        // host cannot join their own team
        $this->join($host, $team->invite_code)->assertSessionHasErrors('invite_code');
        // a second teammate fills the team, a third is refused
        $this->join($this->student('B Two'), $team->invite_code)->assertSessionHasNoErrors();
        $this->join($this->student('C Three'), $team->invite_code)->assertSessionHasErrors('invite_code');
        $this->assertSame(2, GameSession::where('team_id', $team->id)->count());

        // a finished team cannot be joined
        $team->update(['status' => 'finished']);
        $this->join($this->student('D Four'), $team->invite_code)->assertSessionHasErrors('invite_code');
    }

    public function test_session_screen_shows_the_invite_code_only_to_the_host(): void
    {
        $host = $this->student();
        $team = $this->startTeam($host);
        $mate = $this->student('Omar Hassan');
        $this->join($mate, $team->invite_code);
        $second = GameSession::where('user_id', $mate->id)->firstOrFail();

        $this->actingAs($host)->get(route('student.session.show', $team->id))->assertOk()->assertSee($team->invite_code)->assertSee('Omar');
        $this->actingAs($mate)->get(route('student.session.show', $second->id))->assertOk()->assertDontSee($team->invite_code)->assertSee('Sara');
    }

    public function test_verify_code_tells_unity_who_is_the_host(): void
    {
        $host = $this->student();
        $team = $this->startTeam($host);
        $mate = $this->student('Omar Hassan');
        $this->join($mate, $team->invite_code);
        $second = GameSession::where('user_id', $mate->id)->firstOrFail();

        $this->verify($team)->assertOk()->assertJsonPath('team.teamId', $team->id)->assertJsonPath('team.isHost', true)->assertJsonPath('team.size', 2);
        $this->verify($second)->assertOk()->assertJsonPath('team.teamId', $team->id)->assertJsonPath('team.isHost', false);
    }

    public function test_team_endpoint_and_relay_code(): void
    {
        [$team, $second] = $this->teamOfTwo($this->student(), $this->student('Omar Hassan'));

        $hostToken = $this->verify($team)->json('token');
        $mateToken = $this->verify($second)->json('token');

        $this->api($hostToken)->getJson("/api/sessions/{$team->id}/team")
            ->assertOk()->assertJsonPath('isHost', true)->assertJsonPath('relayCode', null)
            ->assertJsonPath('players.0.firstName', 'Sara')->assertJsonPath('players.1.firstName', 'Omar');

        // only the host may set it, and it must look like a join code
        $this->api($mateToken)->putJson("/api/sessions/{$second->id}/team/relay-code", ['relayCode' => 'ABC123'])->assertStatus(403);
        $this->api($hostToken)->putJson("/api/sessions/{$team->id}/team/relay-code", ['relayCode' => 'bad code!'])->assertStatus(422);
        $this->api($hostToken)->putJson("/api/sessions/{$team->id}/team/relay-code", ['relayCode' => 'ABC123'])->assertOk();

        // the teammate reads it
        $this->api($mateToken)->getJson("/api/sessions/{$second->id}/team")->assertOk()->assertJsonPath('isHost', false)->assertJsonPath('relayCode', 'ABC123');

        // a token cannot read another player's session
        $this->api($mateToken)->getJson("/api/sessions/{$team->id}/team")->assertStatus(403);
    }

    public function test_solo_session_has_no_team_endpoint(): void
    {
        $user = $this->student();
        $session = GameSession::create(['user_id' => $user->id, 'room_id' => $this->room->id, 'code' => '123456', 'status' => 'waiting', 'expires_at' => now()->addMinutes(10)]);
        $token = $this->postJson('/api/sessions/verify-code', ['code' => '123456'])->assertOk()->assertJsonMissingPath('team')->json('token');

        $this->api($token)->getJson("/api/sessions/{$session->id}/team")->assertStatus(404);
    }

    public function test_each_player_has_their_own_results_and_score(): void
    {
        [$team, $second] = $this->teamOfTwo($this->student(), $this->student('Omar Hassan'));

        $hostToken = $this->verify($team)->json('token');
        $mateToken = $this->verify($second)->json('token');

        $payload = ['puzzleId' => 'p1', 'conceptTag' => 'Boundary Testing', 'solved' => true, 'timeSeconds' => 30, 'hintsUsed' => 0];
        $this->api($hostToken)->postJson("/api/sessions/{$team->id}/results", $payload + ['attempts' => 1])->assertCreated()->assertJsonPath('score', 100);
        $this->api($mateToken)->postJson("/api/sessions/{$second->id}/results", $payload + ['attempts' => 2])->assertCreated()->assertJsonPath('score', 70);

        $this->assertSame(2, PuzzleResult::where('puzzle_id', 'p1')->count());

        // each ends on their own; the first end does not close the other's session
        $this->api($hostToken)->postJson("/api/sessions/{$team->id}/end", ['reason' => 'escaped'])->assertOk();
        $this->assertSame('in_progress', $second->fresh()->status);
        $this->api($mateToken)->postJson("/api/sessions/{$second->id}/end", ['reason' => 'escaped'])->assertOk();
        $this->assertSame('finished', $second->fresh()->status);
    }
}
