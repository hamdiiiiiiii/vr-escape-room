<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

/**
 * Team rooms: every player has their own game session (so results, scores and
 * reports stay per player). Sessions of one team share team_id, which is the
 * id of the host's session.
 */
return new class extends Migration
{
    public function up(): void
    {
        Schema::table('game_sessions', function (Blueprint $table) {
            $table->unsignedBigInteger('team_id')->nullable()->index();
            $table->string('invite_code', 8)->nullable()->index(); // host only
            $table->string('relay_code', 64)->nullable();          // host only, for the Unity network
        });
    }

    public function down(): void
    {
        Schema::table('game_sessions', function (Blueprint $table) {
            $table->dropColumn(['team_id', 'invite_code', 'relay_code']);
        });
    }
};
