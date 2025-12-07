# Cold Shot Character Overview

This folder contains scripts for the Cold Shot character: a precision sniper with utility and a beam ultimate.

## Abilities
- Primary: Sniper (12 dmg, 1 rps, 7 round magazine, reload ~1.8s)
- Ability 1: Proximity Mine (6 dmg explosion, 5s CD, up to 3 active)
- Ability 2: Stealth (3s invisible or until attack, +move speed, 5s CD after end)
- Ultimate: Beam (Channel up to 5s, then 30 dmg beam that destroys enemy projectiles)

## Scripts
- `ColdShotSniper` : Handles primary weapon ammo, fire rate, reload logic.
- `ColdShotMineAbility` : Places and manages active mines.
- `ColdShotMineInstance` : Behavior for an individual mine (arming, trigger, explosion).
- `ColdShotStealth` : Stealth activation, duration, cancel conditions.
- `ColdShotBeamUltimate` : Channeling and firing the beam ultimate.
- `ColdShotProjectileUtility` : (Optional) Shared helpers (currently minimal).

All values are serialized for tuning in the Inspector.

## TODO / Future
- Headshot multiplier.
- Scope zoom overlay.
- Beam charge VFX / audio ramp.
- Object pooling for mines.
