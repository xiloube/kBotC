# kBot Motor-Control Engine

The mouse movement system is a four-dimensional human motor-control simulation.
It plans an aimed movement, generates a physically coherent trajectory
(position, velocity, acceleration, jerk) and dispatches it to the real cursor in
real time. The old organic mover (`HumanMouse.cs`) is kept as a fallback.

Everything lives in `src/Motor/` and is exposed through `MotorEngine`.

## 1. The four-dimensional state

Every sample of a trajectory is a `TrajectoryPoint`:

| dimension | field | unit |
|---|---|---|
| position | `Position` (Vec2) | screen px |
| velocity | `Velocity` (Vec2) | px / ms |
| acceleration | `Acceleration` (Vec2) | px / ms² |
| jerk | `Jerk` (Vec2) | px / ms³ |

They are not independent random values: a movement is a continuous function
`x(t)` and the engine derives the other three by analytic differentiation
(`v = x'`, `a = x''`, `j = x'''`). Every path model (`MotionPath`) implements
`Evaluate(t, out p, out v, out a, out j)` with closed-form derivatives.

## 2. Movement planner

`MovementPlanner.Plan(start, target, width, config, speedFactor, rng)` produces a
`MovementPlan`:

- distance, direction, unit normal, target width and complexity
- index of difficulty from **Fitts's law**: `ID = log2(2D / W)` (bits)
- duration: `MT = A + B · ID` (seconds), clamped to the profile's
  `[MinDurationMs, MaxDurationMs]`, scaled by the profile and by the *Move speed*
  field (which still accepts a range such as `0.6-1.8`)
- curvature amplitude, noise amplitude, overshoot / correction decisions

A short movement to a small target is therefore planned differently from a long
movement to a large target - duration is not a function of distance alone.

## 3. Trajectory models

### 3.1 Minimum jerk (`MinJerkPath`)

The quintic profile that minimises the integral of squared jerk over the
movement, with `τ = t / T`:

```
position      p(τ) = 10τ³ - 15τ⁴ + 6τ⁵
velocity      p'(τ) = 30τ² - 60τ³ + 30τ⁴
acceleration  p''(τ) = 60τ - 180τ² + 120τ³
jerk          p'''(τ) = 60 - 360τ + 360τ²
```

The displacement is `D · p(τ)` and the time derivatives divide by `T`, `T²`,
`T³`. Peak velocity is `1.875 · D / T` at `τ = 0.5` (verified by the tests).
Position, velocity and acceleration are continuous and zero at both ends.

Curvature is added along the unit normal with the lateral profile

```
l(τ)   = sin³(πτ)
l'(τ)  = 3π sin²(πτ) cos(πτ)
l''(τ) = 3π²(2 sin(πτ) cos²(πτ) - sin³(πτ))
l'''(τ)= 3π³(2 cos³(πτ) - 7 sin²(πτ) cos(πτ))
```

which also has zero value, slope and second derivative at both ends, so the
lateral component cannot move the start or the target.

### 3.2 Bezier (`BezierPath`) - legacy comparison

Cubic Bezier geometry with asymmetric, randomly placed control points, but timed
with the minimum-jerk profile instead of a naive linear parameter:
`B(u(t))` with `u = p(τ)`. The chain rule gives the derivatives:

```
v = B'(u) u'
a = B''(u) u'² + B'(u) u''
j = B'''(u) u'³ + 3 B''(u) u' u'' + B'(u) u'''
```

The geometry decides the shape; the timing profile decides the dynamics.

### 3.3 Stochastic (`NoisePath`)

Correlated, band-limited variation layered over another path - not independent
per-sample jitter. Three harmonics with random phases and decreasing weights:

```
n(τ) = Σ w_k sin(ω_k τ + φ_k) · env(τ)
```

- `env(τ) = sin³(πτ)` so the noise vanishes at both ends with zero slope and
  second derivative.
- frequencies `ω_k` correspond to real hand frequencies (drift ≈ 1.5-3 Hz,
  tremor ≈ 5-6 Hz, fine tremor ≈ 8-10 Hz), converted per movement duration -
  short movements do not get faster noise.
- all derivatives are analytic (product rule), so jerk stays coherent.

### 3.4 Submovement (`SubmovementPath`)

Woodworth's two-component model / Meyer's optimized submovement model:

1. a primary submovement covering 86-99 % of the distance (or 102-108 % when
   an overshoot is planned),
2. 0-N corrective submovements, each covering 65-100 % of the remaining
   distance with a short duration,
3. a final settle exactly onto the target.

Each component is a real min-jerk segment with its own duration and profile.
Corrections are only generated when the plan allows them (difficulty, profile,
overshoot) - not on every movement.

### 3.5 Model combination

`MotorModelFactory` composes the models per requested behaviour:

| setting | pipeline |
|---|---|
| Combined | Submovement( Noise( MinJerk ) ) |
| Min-jerk | MinJerk |
| Stochastic | Noise( MinJerk ) |
| Bezier (legacy) | Bezier |
| Organic (legacy) | old `HumanMouse` implementation |

Composition is mathematical: wrappers add their derivatives to the inner path.

## 4. Timing and sampling

- The trajectory is sampled at a fixed `SampleMs` (default 10 ms) with exact
  analytic values - independent of UI refresh or rendering.
- Dispatch (`MotorEngine.Dispatch`) is **elapsed-time driven**: a stopwatch is
  compared with each sample's timestamp; if the process is late, stale samples
  are skipped instead of being replayed in a burst. There is no assumption that
  every update arrives at an identical interval.
- Dispatch runs on the playback thread, never the UI thread, and checks the
  abort callback between samples (`F11` / `Esc` interrupt safely).

## 5. Profiles

Profiles change the underlying model parameters, not just speed:

| profile | Fitts A/B | duration clamp | curvature | noise | corrections | overshoot |
|---|---|---|---|---|---|---|
| Precise | .100 / .100 s | 120-800 ms | .020 | .010 | 30 % | 2 % |
| Relaxed | .080 / .075 s | 90-620 ms | .040 | .020 | 35 % | 8 % |
| Fast | .050 / .060 s | 60-380 ms | .050 | .025 | 20 % | 12 % |
| Careful | .100 / .110 s | 140-900 ms | .030 | .012 | 85 % | 5 % |

`Custom` uses the `MotorConfig.CustomProfile` values.

## 6. Validation and diagnostics (`TrajectoryMetrics`)

Computed for every generated trajectory and shown in the Motion Lab:

- position / velocity / acceleration continuity (bounded by the global peak
  velocity, acceleration and jerk - mathematically self-consistent thresholds)
- peak and average velocity, peak acceleration, peak jerk
- total duration, travelled path length, direct distance, curvature ratio
- number of corrective submovements, start / end error
- detects: non-finite values, non-monotonic time, position jumps, velocity or
  acceleration discontinuities, unrealistic peaks, excessive jerk, excessive
  curvature

The jerk scale is evaluated per submovement, because short corrective
submovements legitimately have a higher jerk than the main transport.

## 7. Motion Lab (visualizer)

`UI/TrajectoryVisualizerForm.cs` - opened with the **Motion Lab** button:

- start / target / target size / seed / profile inputs
- model checkboxes -> the same movement is generated with each model and drawn
  in one canvas (overlay comparison)
- trajectory graph with start, target box, path, submovements and overshoot
- velocity, acceleration and jerk graphs over time
- movement timeline: primary / overshoot / corrections and acceleration vs.
  deceleration split at peak velocity
- side-by-side metrics table + full diagnostics per model
- playback: Play / Pause / Restart and a scrubber to inspect individual states

A fixed seed reproduces the exact same movement every time.

## 8. Integration

- `Player.cs` - `PlayOptions.MotorModel / MotorProfile / TargetWidth`;
  `MoveHuman()` selects the engine or the legacy mover and falls back to
  `HumanMouse` if the engine throws.
- `MainForm.cs` - **Model** and **Profile** dropdowns next to *Move speed*,
  **Motion Lab** button.
- `.kbot` macro format, scripting and every unrelated part of kBot are
  untouched.

## 9. File map

```
src/Motor/
  Vec2.cs             Vec2, MotorRandom, MotionMath (min-jerk / lateral profiles)
  MotorProfile.cs     MotorModel, MotorProfileKind, MotorProfile presets, MotorConfig
  MovementPlan.cs     MovementPlan + MovementPlanner (Fitts)
  MotionPath.cs       MotionPath base, SubmovementInfo, MinJerkPath
  BezierPath.cs       Bezier geometry with min-jerk timing
  NoisePath.cs        correlated harmonic noise (analytic derivatives)
  SubmovementPath.cs  primary + overshoot + corrective segments
  Trajectory.cs       TrajectoryPoint, Trajectory, MotorModelFactory
  TrajectoryMetrics.cs validation and diagnostics
  MotorEngine.cs      planning -> generation -> elapsed-time dispatch
src/UI/TrajectoryVisualizerForm.cs   Motion Lab
```

## 10. Tests

`tests/TestHarness.cs` covers short / long / horizontal / vertical / diagonal /
negative moves, small and large targets, duration clamping, Fitts monotonicity,
minimum-jerk peak velocity, deterministic seeds, zero-distance movements,
interruption latency, consecutive movements and generation performance for all
four models, plus the legacy Bezier comparison table.
