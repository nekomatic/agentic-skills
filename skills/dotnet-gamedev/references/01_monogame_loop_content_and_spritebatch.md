# MonoGame Lifecycle, `ContentManager` & `SpriteBatch` (.NET 8--10)

## Contents

- [1. `Game` Lifecycle & Safe Initialization](#1-game-lifecycle--safe-initialization)
- [2. `ContentManager` & Asynchronous Asset Loading](#2-contentmanager--asynchronous-asset-loading)
- [3. `SpriteBatch` Sorting & Draw-Call Hygiene](#3-spritebatch-sorting--draw-call-hygiene)
- [4. Input Edge Detection & Pooled Entities](#4-input-edge-detection--pooled-entities)

## 1. `Game` Lifecycle & Safe Initialization

Every MonoGame app derives from `Game`: `Initialize` -> `LoadContent` ->
repeated `Update` / `Draw` -> `UnloadContent`.

- Set `IsFixedTimeStep = true` and `TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60.0)`
  for deterministic 60 Hz simulation.
- Keep `SpriteBatch` nullable (`SpriteBatch? _spriteBatch`) and guard against
  uninitialized use instead of suppressing warnings with `null!`.
- Never mutate gameplay state inside `Draw`; MonoGame may skip `Draw` under
  load (`gameTime.IsRunningSlowly`).

## 2. `ContentManager` & Asynchronous Asset Loading

- Preprocess textures, fonts, audio, and effects via the Content Pipeline
  (MGCB) into `.xnb` GPU-friendly formats during build time.
- Dispose/unload unused scene assets via `Content.Unload()` on transitions so
  GPU memory stays bounded.
- Offload heavy disk parsing/level decoding to background tasks with a loading
  state so mobile watchdogs never kill the app during startup.

## 3. `SpriteBatch` Sorting & Draw-Call Hygiene

- Group sprites sharing a texture atlas and pass `SpriteSortMode.Texture` inside
  a single `Begin` / `End` pair per layer.
- Avoid creating new `Texture2D`, `Rectangle[]`, or `Color` reference buffers
  every frame; store reusable structs as fields.
- Target under ~100 draw calls per frame on integrated/mobile GPUs where
  possible.

## 4. Input Edge Detection & Pooled Entities

Compare `_previousKeyboard` and `_currentKeyboard` snapshots to detect fresh
presses (`current.IsKeyDown(k) && !previous.IsKeyDown(k)`). Pre-allocate
projectiles and particles inside a `Queue<T>` / array pool and reset fields in
place instead of invoking `new` during combat loops.
