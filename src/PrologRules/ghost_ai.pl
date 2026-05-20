% ──────────────────────────────────────────────
%  Ghost AI Rules for Pacman — Prolog
%  Note: no if-then (->) or semicolons (;) — uses multiple clauses instead
% ──────────────────────────────────────────────

% ── Mode routing ──────────────────────────────

ghost_direction(Ghost, GX, GY, CurDir, Dir) :-
    ghost_mode(frightened),
    ghost_direction_frightened(Ghost, GX, GY, CurDir, Dir).

ghost_direction(Ghost, GX, GY, CurDir, Dir) :-
    ghost_mode(scatter),
    ghost_direction_scatter(Ghost, GX, GY, CurDir, Dir).

ghost_direction(Ghost, GX, GY, CurDir, Dir) :-
    ghost_mode(chase),
    ghost_direction_chase(Ghost, GX, GY, CurDir, Dir).

ghost_direction(Ghost, GX, GY, CurDir, Dir) :-
    ghost_mode(eaten),
    ghost_direction_go_home(Ghost, GX, GY, CurDir, Dir).

% ── Chase mode ────────────────────────────────

% Blinky: directly targets Pacman
ghost_direction_chase(0, GX, GY, CurDir, Dir) :-
    player_position(PX, PY),
    move_toward(GX, GY, PX, PY, CurDir, Dir).

% Pinky: targets 4 tiles ahead of Pacman
ghost_direction_chase(1, GX, GY, CurDir, Dir) :-
    player_position(PX, PY),
    player_direction(PDir),
    ahead_4(PX, PY, PDir, TX, TY),
    move_toward(GX, GY, TX, TY, CurDir, Dir).

% Inky: mirror of Blinky relative to 2 tiles ahead of Pacman
ghost_direction_chase(2, GX, GY, CurDir, Dir) :-
    player_position(PX, PY),
    player_direction(PDir),
    ahead_2(PX, PY, PDir, AX, AY),
    blinky_position(BX, BY),
    TX is 2 * AX - BX,
    TY is 2 * AY - BY,
    move_toward(GX, GY, TX, TY, CurDir, Dir).

% Clyde close: scatter if within 8 tiles
ghost_direction_chase(3, GX, GY, CurDir, Dir) :-
    player_position(PX, PY),
    distance(GX, GY, PX, PY, Dist),
    Dist < 8,
    ghost_scatter_target(3, TX, TY),
    move_toward(GX, GY, TX, TY, CurDir, Dir).

% Clyde far: chase if 8+ tiles away
ghost_direction_chase(3, GX, GY, CurDir, Dir) :-
    player_position(PX, PY),
    distance(GX, GY, PX, PY, Dist),
    Dist >= 8,
    move_toward(GX, GY, PX, PY, CurDir, Dir).

% ── Scatter mode ──────────────────────────────

ghost_direction_scatter(Ghost, GX, GY, CurDir, Dir) :-
    ghost_scatter_target(Ghost, TX, TY),
    move_toward(GX, GY, TX, TY, CurDir, Dir).

ghost_scatter_target(0, TX, TY) :- maze_width(W), TX is W - 2, TY = 1.
ghost_scatter_target(1, TX, TY) :- TX = 1, TY = 1.
ghost_scatter_target(2, TX, TY) :- maze_width(W), maze_height(H), TX is W - 2, TY is H - 2.
ghost_scatter_target(3, TX, TY) :- maze_height(H), TX = 1, TY is H - 2.

% ── Frightened mode ───────────────────────────

% Try to move away from player (first option)
ghost_direction_frightened(Ghost, GX, GY, CurDir, Dir) :-
    player_position(PX, PY),
    move_away(GX, GY, PX, PY, CurDir, Dir).

% Fallback: move randomly
ghost_direction_frightened(Ghost, GX, GY, CurDir, Dir) :-
    move_random(GX, GY, CurDir, Dir).

% ── Eaten mode ────────────────────────────────

ghost_direction_go_home(Ghost, GX, GY, CurDir, Dir) :-
    ghost_house_entrance(HX, HY),
    move_toward(GX, GY, HX, HY, CurDir, Dir).

ghost_house_entrance(10, 8).

% ── Movement primitives ───────────────────────

move_toward(GX, GY, TX, TY, CurDir, Dir) :-
    available_directions(GX, GY, CurDir, Dirs),
    best_direction_toward(GX, GY, TX, TY, Dirs, Dir).

move_away(GX, GY, TX, TY, CurDir, Dir) :-
    available_directions(GX, GY, CurDir, Dirs),
    best_direction_away(GX, GY, TX, TY, Dirs, Dir).

move_random(GX, GY, CurDir, Dir) :-
    available_directions(GX, GY, CurDir, Dirs),
    first_direction(Dirs, Dir).

% ── Direction selection ───────────────────────

% Pick the direction that minimizes distance to target
best_direction_toward(GX, GY, TX, TY, [D|Rest], Best) :-
    direction_delta(D, DX, DY),
    NX is GX + DX,
    NY is GY + DY,
    distance(NX, NY, TX, TY, MyDist),
    find_best_toward(GX, GY, TX, TY, Rest, D, MyDist, Best).

find_best_toward(_, _, _, _, [], BestSoFar, _, BestSoFar).
find_best_toward(GX, GY, TX, TY, [D|Rest], BestSoFar, BestDist, Best) :-
    direction_delta(D, DX, DY),
    NX is GX + DX,
    NY is GY + DY,
    distance(NX, NY, TX, TY, MyDist),
    MyDist < BestDist,
    find_best_toward(GX, GY, TX, TY, Rest, D, MyDist, Best).
find_best_toward(GX, GY, TX, TY, [_|Rest], BestSoFar, BestDist, Best) :-
    find_best_toward(GX, GY, TX, TY, Rest, BestSoFar, BestDist, Best).

% Pick the direction that maximizes distance from target
best_direction_away(GX, GY, TX, TY, [D|Rest], Best) :-
    direction_delta(D, DX, DY),
    NX is GX + DX,
    NY is GY + DY,
    distance(NX, NY, TX, TY, MyDist),
    find_best_away(GX, GY, TX, TY, Rest, D, MyDist, Best).

find_best_away(_, _, _, _, [], BestSoFar, _, BestSoFar).
find_best_away(GX, GY, TX, TY, [D|Rest], BestSoFar, BestDist, Best) :-
    direction_delta(D, DX, DY),
    NX is GX + DX,
    NY is GY + DY,
    distance(NX, NY, TX, TY, MyDist),
    MyDist > BestDist,
    find_best_away(GX, GY, TX, TY, Rest, D, MyDist, Best).
find_best_away(GX, GY, TX, TY, [_|Rest], BestSoFar, BestDist, Best) :-
    find_best_away(GX, GY, TX, TY, Rest, BestSoFar, BestDist, Best).

% Return first element of a list
first_direction([D|_], D).

% ── Direction deltas ──────────────────────────

direction_delta(up, 0, -1).
direction_delta(down, 0, 1).
direction_delta(left, -1, 0).
direction_delta(right, 1, 0).
direction_delta(none, 0, 0).

% ── Lookahead helpers ─────────────────────────

ahead_4(PX, PY, up, TX, TY) :- TX = PX, TY is PY - 4.
ahead_4(PX, PY, down, TX, TY) :- TX = PX, TY is PY + 4.
ahead_4(PX, PY, left, TX, TY) :- TX is PX - 4, TY = PY.
ahead_4(PX, PY, right, TX, TY) :- TX is PX + 4, TY = PY.
ahead_4(PX, PY, none, TX, TY) :- TX = PX, TY = PY.

ahead_2(PX, PY, up, TX, TY) :- TX = PX, TY is PY - 2.
ahead_2(PX, PY, down, TX, TY) :- TX = PX, TY is PY + 2.
ahead_2(PX, PY, left, TX, TY) :- TX is PX - 2, TY = PY.
ahead_2(PX, PY, right, TX, TY) :- TX is PX + 2, TY = PY.
ahead_2(PX, PY, none, TX, TY) :- TX = PX, TY = PY.

% ── Distance ──────────────────────────────────

distance(X1, Y1, X2, Y2, Dist) :-
    DX is X2 - X1,
    DY is Y2 - Y1,
    abs_val(DX, ADX),
    abs_val(DY, ADY),
    Dist is ADX + ADY.

abs_val(X, X) :- X >= 0.
abs_val(X, Y) :- X < 0, Y is -X.
