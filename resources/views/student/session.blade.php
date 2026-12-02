<x-app-layout>
    <x-page-heading
        :title="$session['room_name']"
        description="VR Escape Room Session Access & Connection Screen">
        <x-slot name="actions">
            <a href="{{ route('student.dashboard') }}">
                <x-secondary-button type="button">
                    &larr; Back to Dashboard
                </x-secondary-button>
            </a>
        </x-slot>
    </x-page-heading>

    <div
        x-data="{
            status: '{{ $session['status'] }}',
            expiresAt: '{{ $session['expires_at'] }}',
            remainingSeconds: {{ max(0, (int) \Illuminate\Support\Carbon::now()->diffInSeconds(\Illuminate\Support\Carbon::parse($session['expires_at']), false)) }},
            minutes: '{{ sprintf('%02d', max(0, floor(max(0, (int) \Illuminate\Support\Carbon::now()->diffInSeconds(\Illuminate\Support\Carbon::parse($session['expires_at']), false)) / 60))) }}',
            seconds: '{{ sprintf('%02d', max(0, floor(max(0, (int) \Illuminate\Support\Carbon::now()->diffInSeconds(\Illuminate\Support\Carbon::parse($session['expires_at']), false)) % 60))) }}',
            timer: null,
            pollingInterval: null,
            isReconnecting: false,
          
            init() {
                this.updateCountdown();
                if (this.status === 'waiting') {
                    this.timer = setInterval(() => {
                        this.updateCountdown();
                    }, 1000);
                }

                if (this.status !== 'expired' && this.status !== 'finished') {
                    this.startPolling();
                }
            },

            updateCountdown() {
                const diff = Math.max(0, Math.floor((new Date(this.expiresAt).getTime() - Date.now()) / 1000));
                this.remainingSeconds = diff;
                const m = Math.floor(diff / 60);
                const s = diff % 60;
                this.minutes = String(m).padStart(2, '0');
                this.seconds = String(s).padStart(2, '0');

                if (diff <= 0 && this.status === 'waiting') {
                    this.status = 'expired';
                    if (this.timer) {
                        clearInterval(this.timer);
                        this.timer = null;
                    }
                    this.stopPolling();
                }
            },

            startPolling() {
                if (this.pollingInterval) return;
                this.pollingInterval = setInterval(() => {
                    this.pollStatus();
                }, 3000);
            },

            stopPolling() {
                if (this.pollingInterval) {
                    clearInterval(this.pollingInterval);
                    this.pollingInterval = null;
                }
            },

            async pollStatus() {
                if (this.status === 'expired' || this.status === 'finished') {
                    this.stopPolling();
                    return;
                }

                try {
                    const res = await fetch('{{ route('student.session.status', $session['id']) }}', {
                        headers: {
                            'Accept': 'application/json',
                            'X-Requested-With': 'XMLHttpRequest'
                        }
                    });

                    if (!res.ok) {
                        throw new Error('HTTP error ' + res.status);
                    }

                    const data = await res.json();
                    this.isReconnecting = false;

                    if (data.status && data.status !== this.status) {
                        this.status = data.status;

                        if (this.status === 'in_progress') {
                            if (this.timer) {
                                clearInterval(this.timer);
                                this.timer = null;
                            }
                        }

                        if (this.status === 'expired' || this.status === 'finished') {
                            this.stopPolling();
                            if (this.timer) {
                                clearInterval(this.timer);
                                this.timer = null;
                            }
                        }
                    }

                    if (data.expires_at) {
                        this.expiresAt = data.expires_at;
                    }
                } catch (error) {
                    this.isReconnecting = true;
                }
            },

          
        }"
        class="max-w-3xl mx-auto space-y-6">
        <!-- Progress steps (visual) -->
        <ol aria-label="Steps" class="flex flex-wrap gap-2.5 font-mono text-[13px] list-none p-0 m-0">
            @foreach (['Pick a room', 'Enter code in headset', 'Play'] as $i => $label)
                <li class="flex items-center gap-2.5 px-3.5 py-2 rounded-full border"
                    :class="{{ $i }} === (status === 'waiting' ? 1 : 2) ? 'border-amber-500 text-gray-900' : ({{ $i }} < (status === 'waiting' ? 1 : 2) ? 'border-gray-200 text-gray-500' : 'border-gray-200 text-gray-500')">
                    <span class="w-[22px] h-[22px] rounded-full text-chamber-950 font-semibold text-xs grid place-items-center"
                          :class="{{ $i }} < (status === 'waiting' ? 1 : 2) ? 'bg-emerald-500' : ({{ $i }} === (status === 'waiting' ? 1 : 2) ? 'bg-amber-500' : 'bg-gray-300')"
                          x-text="{{ $i }} < (status === 'waiting' ? 1 : 2) ? '✓' : '{{ $i + 1 }}'">{{ $i + 1 }}</span>
                    {{ $label }}
                </li>
            @endforeach
        </ol>

        <!-- Top Overview Header Card -->
        <x-card class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
            <div>
                <span class="font-mono text-[11px] font-bold text-gray-500 uppercase tracking-wider">Mission Session</span>
                <h2 class="text-xl font-bold text-gray-900 mt-0.5">Session #{{ $session['id'] }}</h2>
            </div>

            <div class="flex items-center gap-3">
                <!-- Reconnecting indicator -->
                <span
                    x-show="isReconnecting"
                    class="text-xs text-amber-700 font-semibold inline-flex items-center gap-1.5 px-2.5 py-1 rounded-sm bg-amber-50 border border-amber-200"
                    style="display: none;">
                    <span class="w-1.5 h-1.5 rounded-sm bg-amber-500 animate-pulse"></span>
                    Reconnecting...
                </span>

                <span class="text-xs text-gray-500 font-medium">Current Status:</span>
                <template x-if="status === 'waiting'">
                    <x-status-badge status="waiting" />
                </template>
                <template x-if="status === 'in_progress'">
                    <x-status-badge status="in_progress" />
                </template>
                <template x-if="status === 'finished'">
                    <x-status-badge status="finished" />
                </template>
                <template x-if="status === 'expired'">
                    <x-status-badge status="expired" />
                </template>

                {{-- Non-JS / initial server fallback --}}
                <noscript>
                    <x-status-badge :status="$session['status']" />
                </noscript>
            </div>
        </x-card>

        @if (!empty($session['team']))
            <x-card title="Team room" description="Each player has their own code and their own score.">
                @if ($session['invite_code'])
                    <p class="text-sm text-gray-600">Give this invite code to your teammate:</p>
                    <p class="font-mono text-3xl font-bold tracking-[.18em] text-amber-500 select-all mt-1">{{ $session['invite_code'] }}</p>
                @endif
                <ul class="mt-3 space-y-1 list-none p-0 m-0 text-sm text-gray-700">
                    @foreach ($session['team'] as $player)
                        <li>{{ $player['name'] }}@if ($player['is_host']) <span class="text-xs text-gray-500">(host)</span>@endif
                            <span class="font-mono text-xs text-gray-500">&middot; {{ $player['status'] }}</span></li>
                    @endforeach
                    @if (count($session['team']) < \App\Services\SessionService::TEAM_SIZE)
                        <li class="text-gray-500">Waiting for your teammate to join&hellip;</li>
                    @endif
                </ul>
            </x-card>
        @endif

        <!-- STATE 1: WAITING (Code & Countdown) -->
        <div x-show="status === 'waiting'" @if($session['status'] !== 'waiting') style="display: none;" @endif>
            <x-card class="hud-panel-hot text-center py-8 sm:py-10 overflow-hidden relative"><div class="hud-hazard absolute top-0 inset-x-0 h-3" aria-hidden="true"></div><div class="pt-3"></div>
                <span class="inline-flex items-center gap-1.5 px-3 py-1 rounded-sm text-xs font-semibold bg-amber-50 text-amber-800 border border-amber-200">
                    <span class="w-2 h-2 rounded-sm bg-amber-500 animate-ping"></span>
                    Waiting for VR Keypad Entry
                </span>

                <h3 class="text-lg font-bold text-gray-900 mt-4">Your 6-Digit VR Access Code</h3>
                <p class="text-xs sm:text-sm text-gray-500 mt-1 max-w-md mx-auto">
                    Type this unique code into the keypad console inside the VR headset to unlock the room doors.
                </p>

                <!-- Big 6-Digit Code Box -->
                <div class="my-6 max-w-sm mx-auto">
                    <div class="bg-chamber-950 border-2 border-amber-500 rounded-xl p-4 sm:p-8 text-center shadow-[inset_0_0_30px_#ff8a3d1f,0_0_30px_#ff8a3d2e]">
                        <span class="font-mono text-4xl sm:text-5xl font-bold tracking-[.18em] pl-[.18em] text-amber-500 [text-shadow:0_0_16px_#ff8a3d99] select-all block whitespace-nowrap">
                            {{ $session['code'] }}
                        </span>
                    </div>
                </div>

                <!-- Short Steps -->
                <div class="max-w-md mx-auto grid grid-cols-1 sm:grid-cols-2 gap-3 text-left">
                    <div class="flex items-center gap-3 p-3.5 rounded-lg bg-gray-50 border border-gray-100">
                        <span class="w-6 h-6 rounded-lg bg-indigo-600 text-slate-50 text-xs font-bold flex items-center justify-center shrink-0">1</span>
                        <p class="text-xs sm:text-sm font-semibold text-gray-800 leading-snug">1. Put on the headset.</p>
                    </div>
                    <div class="flex items-center gap-3 p-3.5 rounded-lg bg-gray-50 border border-gray-100">
                        <span class="w-6 h-6 rounded-lg bg-indigo-600 text-slate-50 text-xs font-bold flex items-center justify-center shrink-0">2</span>
                        <p class="text-xs sm:text-sm font-semibold text-gray-800 leading-snug">2. Type this code on the keypad.</p>
                    </div>
                </div>

                <!-- In the headset -->
                <div class="max-w-md mx-auto mt-4 text-left p-4 rounded-lg border border-gray-100 bg-chamber-950/60">
                    <p class="hud-eyebrow mb-2">// in the headset</p>
                    <p class="text-sm text-gray-700 leading-7"><span class="font-mono text-amber-500">01</span>&nbsp; Open BugHunt VR on the headset</p>
                    <p class="text-sm text-gray-700 leading-7"><span class="font-mono text-amber-500">02</span>&nbsp; Point at the keypad on the door</p>
                    <p class="text-sm text-gray-700 leading-7"><span class="font-mono text-amber-500">03</span>&nbsp; Enter the 6 digits and press &#10003;</p>
                </div>

                <!-- 10-Minute Countdown Display -->
                <div class="mt-8 pt-6 border-t border-gray-100 flex flex-col items-center justify-center gap-1.5 text-center">
                    <span class="text-xs font-bold text-gray-400 uppercase tracking-wider">Code Expiration Countdown</span>
                    <div class="inline-flex items-center gap-2 font-mono text-2xl sm:text-3xl font-bold text-gray-800">
                        <svg class="w-6 h-6 text-indigo-600" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 8v4l3 3m6-3a9 9 0 11-18 0 9 9 0 0118 0z" />
                        </svg>
                        <span x-text="minutes + ':' + seconds">
                            {{ sprintf('%02d:%02d', max(0, floor(max(0, (int) \Illuminate\Support\Carbon::now()->diffInSeconds(\Illuminate\Support\Carbon::parse($session['expires_at']), false)) / 60)), max(0, floor(max(0, (int) \Illuminate\Support\Carbon::now()->diffInSeconds(\Illuminate\Support\Carbon::parse($session['expires_at']), false)) % 60))) }}
                        </span>
                    </div>
                    <p class="text-xs text-gray-500">
                        Code expires at {{ \Illuminate\Support\Carbon::parse($session['expires_at'])->format('H:i:s') }}
                    </p>
                </div>
            </x-card>
        </div>

        <!-- STATE 2: IN_PROGRESS -->
        <div x-show="status === 'in_progress'" @if($session['status'] !== 'in_progress') style="display: none;" @endif>
            <x-card class="text-center py-10 sm:py-12 border-t-4 border-t-blue-500">
                <div class="w-16 h-16 mx-auto mb-4 rounded-lg bg-blue-50 text-blue-600 flex items-center justify-center shadow-xs">
                    <svg class="w-8 h-8" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M14.752 11.168l-3.197-2.132A1 1 0 0010 9.87v4.263a1 1 0 001.555.832l3.197-2.132a1 1 0 000-1.664z" />
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
                    </svg>
                </div>
                <h3 class="text-2xl font-bold text-gray-900">You are in the room! Play in VR</h3>
                <p class="text-sm text-gray-600 mt-2 max-w-md mx-auto">
                    Your VR headset is connected to this escape room session. Wear your headset and start finding testing bugs!
                </p>
                <div class="mt-6 inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-blue-50 text-blue-700 text-xs font-semibold">
                    <span class="w-2 h-2 rounded-sm bg-blue-500 animate-ping"></span>
                    Escape Room In Progress
                </div>
            </x-card>
        </div>

        <!-- STATE 3: FINISHED -->
        <div x-show="status === 'finished'" @if($session['status'] !== 'finished') style="display: none;" @endif>
            <x-card class="text-center py-10 sm:py-12 border-t-4 border-t-emerald-500">
                <div class="w-16 h-16 mx-auto mb-4 rounded-lg bg-emerald-50 text-emerald-600 flex items-center justify-center shadow-xs">
                    <svg class="w-8 h-8" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z" />
                    </svg>
                </div>
                <h3 class="text-2xl font-bold text-gray-900">Session Completed!</h3>
                <p class="text-sm text-gray-600 mt-2 max-w-md mx-auto">
                    Great job! You have escaped the room and completed software testing puzzles. Your final evaluation report is ready.
                </p>
                <div class="mt-8 flex justify-center">
                    <a href="{{ route('reports.show', $session['id']) }}">
                        <x-primary-button type="button" class="px-6 py-3">
                            Open report &rarr;
                        </x-primary-button>
                    </a>
                </div>
            </x-card>
        </div>

        <!-- STATE 4: EXPIRED -->
        <div x-show="status === 'expired'" @if($session['status'] !== 'expired') style="display: none;" @endif>
            <x-card class="text-center py-10 sm:py-12 border-t-4 border-t-gray-400">
                <div class="w-16 h-16 mx-auto mb-4 rounded-lg bg-gray-100 text-gray-600 flex items-center justify-center shadow-xs">
                    <svg class="w-8 h-8" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 8v4m0 4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
                    </svg>
                </div>
                <h3 class="text-2xl font-bold text-gray-900">This code has expired</h3>
                <p class="text-sm text-gray-500 mt-2 max-w-md mx-auto">
                    The 10-minute countdown window passed before the code was entered on the VR keypad. Click below to generate a fresh code!
                </p>
                <div class="mt-8 flex justify-center">
                    <form method="POST" action="{{ route('student.start-room.create', $session['room_id']) }}">
                        @csrf
                        <x-primary-button type="submit" class="px-6 py-3">
                            Get new code &rarr;
                        </x-primary-button>
                    </form>
                </div>
            </x-card>
        </div>

        <!-- Single Dev Tool Button (Local only, async fetch, no whole page reload) -->
           
</x-app-layout>
