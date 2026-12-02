<?php

use App\Http\Controllers\Api\ReportApiController;
use App\Http\Controllers\Api\ApprovedPuzzlesApiController;
use App\Http\Controllers\Api\StudentInsightsApiController;
use App\Http\Controllers\AvatarController;
use App\Http\Controllers\ClassBriefingController;
use App\Http\Controllers\GeneratedPuzzleController;
use App\Http\Controllers\InstructorController;
use App\Http\Controllers\ProfileController;
use App\Http\Controllers\ReportController;
use App\Http\Controllers\StudentController;
use Illuminate\Support\Facades\Route;

Route::get('/', function () {
    return view('welcome');
});

Route::get('/dashboard', function () {
    if (request()->user()->isInstructor()) {
        return redirect()->route('instructor.dashboard');
    }

    return redirect()->route('student.dashboard');
})->middleware(['auth', 'verified'])->name('dashboard');

Route::middleware(['auth', 'role:student'])->group(function () {
    Route::get('/student/dashboard', [StudentController::class, 'dashboard'])->name('student.dashboard');
    // Old GET link: only redirects to the dashboard.
    Route::get('/rooms/{id}/start', [StudentController::class, 'startRoom'])->name('student.start-room');
    Route::post('/rooms/{id}/start', [StudentController::class, 'createSession'])->name('student.start-room.create');

    Route::post('/team/join', [StudentController::class, 'joinTeam'])->name('student.team.join');
    Route::get('/student/avatar', [AvatarController::class, 'show'])->name('student.avatar');
    Route::put('/student/avatar', [AvatarController::class, 'update'])->name('student.avatar.update');
    Route::post('/student/squad/add', [AvatarController::class, 'addPlayer'])->name('student.squad.add');
    Route::delete('/student/squad/members/{id}', [AvatarController::class, 'removePlayer'])->whereNumber('id')->name('student.squad.remove');
    Route::post('/student/squad/leave', [AvatarController::class, 'leaveSquad'])->name('student.squad.leave');

    Route::get('/sessions/{id}', [StudentController::class, 'showSession'])->name('student.session.show');
    Route::get('/sessions/{id}/status', [StudentController::class, 'sessionStatus'])->name('student.session.status');
});

Route::middleware(['auth', 'role:instructor'])->group(function () {
    Route::get('/instructor/dashboard', [InstructorController::class, 'dashboard'])
        ->name('instructor.dashboard');
    Route::get('/instructor/export/gradebook', [InstructorController::class, 'exportGradebook'])
        ->name('instructor.export.gradebook');
    Route::get('/instructor/content-pack', [InstructorController::class, 'contentPack'])
        ->name('instructor.content-pack');
    Route::post('/instructor/class-briefing', [ClassBriefingController::class, 'write'])
        ->name('instructor.class-briefing.write');
    Route::post('/instructor/generated-puzzles', [GeneratedPuzzleController::class, 'store'])
        ->name('instructor.generated-puzzles.store');
    Route::post('/instructor/generated-puzzles/{id}/approve', [GeneratedPuzzleController::class, 'approve'])
        ->whereNumber('id')->name('instructor.generated-puzzles.approve');
    Route::post('/instructor/generated-puzzles/{id}/reject', [GeneratedPuzzleController::class, 'reject'])
        ->whereNumber('id')->name('instructor.generated-puzzles.reject');
});

Route::middleware('auth')->group(function () {
    Route::get('/reports/{id}', [ReportController::class, 'show'])->name('reports.show');

    Route::get('/api/sessions/{id}/report', [ReportApiController::class, 'show'])
        ->whereNumber('id')->name('api.sessions.report');

    Route::get('/api/students/{id}/weak-points', [StudentInsightsApiController::class, 'weakPoints'])
        ->whereNumber('id')->name('api.students.weak-points');

    Route::get('/api/students/{id}/puzzles', [ApprovedPuzzlesApiController::class, 'show'])
        ->whereNumber('id')->name('api.students.puzzles');

    Route::get('/profile', [ProfileController::class, 'edit'])->name('profile.edit');
    Route::patch('/profile', [ProfileController::class, 'update'])->name('profile.update');
});

require __DIR__.'/auth.php';