<?php

use App\Http\Controllers\Api\HintApiController;
use App\Http\Controllers\Api\SessionApiController;
use App\Http\Controllers\Api\TeamApiController;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\Route;

Route::get('/user', function (Request $request) {
    return $request->user();
})->middleware('auth:sanctum');

Route::post('/sessions/verify-code', [SessionApiController::class, 'verifyCode'])
    ->middleware('throttle:10,1');
Route::middleware('auth:sanctum')->group(function () {
    Route::post('/sessions/{id}/results', [SessionApiController::class, 'storeResult'])->whereNumber('id');
    Route::post('/sessions/{id}/hint', [HintApiController::class, 'show'])->whereNumber('id')->middleware('throttle:30,1');
    Route::get('/sessions/{id}/team', [TeamApiController::class, 'show'])->whereNumber('id');
    Route::put('/sessions/{id}/team/relay-code', [TeamApiController::class, 'setRelayCode'])->whereNumber('id');
    Route::post('/sessions/{id}/end', [SessionApiController::class, 'endSession'])->whereNumber('id');
});