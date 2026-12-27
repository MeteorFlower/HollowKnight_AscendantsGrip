using GlobalEnums;
using HarmonyLib;
using UnityEngine;

namespace HK_AscendantsGrip.Core {
internal static class WallClingController {
  // Wall cling and wall slide values from Silksong's HeroController.
  private const float ClingCooldown = 0.3f;
  private const float ClingDecel = 80f;
  private const float ClingMaxFallSpeed = 10f;
  private const float WallSlideStickTime = 0.15f;
  private const float WallSlideAccel = -24f;

  // Half-height wall check shared by wall cling and Superdash wall charge.
  private const float WallCheckDistance = 0.75f;
  private const int WallCheckLayerMask = 1 << (int)PhysLayers.TERRAIN;
  private const float WallCheckHeightFraction = 0.5f;

  private static readonly AccessTools
      .FieldRef<HeroController, Rigidbody2D> RigidbodyField =
      AccessTools.FieldRefAccess<HeroController, Rigidbody2D>("rb2d");
  private static readonly AccessTools
      .FieldRef<HeroController, GameManager> GameManagerField =
      AccessTools.FieldRefAccess<HeroController, GameManager>("gm");
  private static readonly AccessTools
      .FieldRef<HeroController, HeroAudioController> AudioControllerField =
      AccessTools.FieldRefAccess<HeroController, HeroAudioController>(
          "audioCtrl");
  private static readonly AccessTools
      .FieldRef<HeroController, bool> PlayingWallslideClipField =
      AccessTools.FieldRefAccess<HeroController, bool>("playingWallslideClip");
  private static readonly AccessTools
      .FieldRef<HeroController, float> WallslideClipTimerField =
      AccessTools.FieldRefAccess<HeroController, float>("wallslideClipTimer");
  private static readonly AccessTools
      .FieldRef<HeroController, Collider2D> ColliderField =
      AccessTools.FieldRefAccess<HeroController, Collider2D>("col2d");

  private sealed class State {
    internal HeroController Hero;
    internal bool WallSliding;
    internal bool Clinging;
    internal bool GravityDisabled;
    internal bool Suspended;
    internal float Cooldown;
    internal float ClingVelocityY;
    internal float SlideVelocityY;
    internal float StickTimer;
    internal Transform CheckTop;
    internal Vector3 CheckTopOriginalLocalPosition;
    internal bool CheckTopModified;
    internal bool CheckConfigured;
  }

  private static State _state;
  private static bool CallingGravity;

  internal static void Update(HeroController hero) {
    if (hero == null || QuitToMenu.IsQuitting) {
      return;
    }
    WallClingSound.Prepare(hero);
    State state = GetState(hero);
    if (!state.CheckConfigured) {
      ConfigureCheckTop(hero, state);
    }
    GameManager gm = GameManagerField(hero);
    if (gm != null && gm.isPaused) {
      return;
    }

    HeroControllerStates cState = hero.cState;
    if (IsVanillaCharge(cState)) {
      SuspendForVanilla(state);
    } else {
      if (state.Suspended) {
        ResumeFromSuspend(state);
      }
      bool wallSliding = cState != null && cState.wallSliding && !cState.dead &&
                         !cState.hazardDeath;
      if (wallSliding) {
        if (!state.WallSliding) {
          EnterWallSlide(state);
        }
        EnsureGravityDisabled(hero, state);
        bool holdingTowardWall = IsHoldingTowardWall(hero);
        bool canCling = holdingTowardWall && state.Cooldown <= 0f &&
                        hero.playerData != null &&
                        hero.playerData.hasWalljump &&
                        HasWallSupport(hero, state);
        bool wasClinging = state.Clinging;
        if (canCling) {
          if (!wasClinging) {
            EnterCling(hero, state);
          }
          state.Clinging = true;
          SuppressWallslideAudio(hero);
        } else {
          if (wasClinging) {
            state.Cooldown = ClingCooldown;
            ResetMotion(state);
          }
          state.Clinging = false;
        }
      } else if (state.WallSliding) {
        LeaveWallSlide(state);
      }
    }

    if (state.Cooldown > 0f) {
      state.Cooldown = Mathf.Max(0f, state.Cooldown - Time.deltaTime);
    }
  }

  internal static void FixedUpdate(HeroController hero) {
    if (hero == null) {
      return;
    }
    State state = _state;
    if (state == null || !ReferenceEquals(state.Hero, hero)) {
      return;
    }
    if (IsVanillaCharge(hero.cState)) {
      return;
    }
    HeroControllerStates cState = hero.cState;
    if (cState == null) {
      return;
    }
    // Once Wall Charge ends or cancels, the FSM restores wall sliding before
    // the next Update. Keep vertical speed at zero and gravity off for that
    // fixed step.
    if (state.Suspended) {
      if (cState.wallSliding) {
        if (cState.onConveyorV) {
          return;
        }
        Rigidbody2D suspendedRb2d = RigidbodyField(hero);
        if (suspendedRb2d != null) {
          SetVelocityY(suspendedRb2d, 0f);
        }
        EnsureGravityDisabled(hero, state);
      }
      return;
    }
    if (!state.WallSliding) {
      if (cState.wallSliding) {
        EnsureGravityDisabled(hero, state);
      }
      return;
    }
    if (!cState.wallSliding) {
      LeaveWallSlide(state);
      return;
    }
    if (cState.onConveyorV) {
      return;
    }
    EnsureGravityDisabled(hero, state);
    Rigidbody2D rb2d = RigidbodyField(hero);
    if (rb2d == null) {
      return;
    }

    float dt = Time.fixedDeltaTime;
    float velocityY;
    if (state.Clinging) {
      velocityY = Mathf.Clamp(state.ClingVelocityY, -ClingMaxFallSpeed, 0f);
      velocityY = Mathf.Min(velocityY + ClingDecel * dt, 0f);
      state.ClingVelocityY = velocityY;
      state.StickTimer = 0f;
      state.SlideVelocityY = 0f;
    } else {
      if (state.StickTimer < WallSlideStickTime) {
        state.StickTimer += dt;
        state.SlideVelocityY = 0f;
      } else {
        state.SlideVelocityY += WallSlideAccel * dt;
      }
      velocityY = state.SlideVelocityY;
    }

    SetVelocityY(rb2d, velocityY);
  }

  internal static void Shutdown() {
    State state = _state;
    _state = null;
    if (state != null) {
      ReleaseState(state);
    }
  }

  private static State GetState(HeroController hero) {
    if (_state == null || !ReferenceEquals(_state.Hero, hero)) {
      if (_state != null) {
        ReleaseState(_state);
      }
      _state = new State { Hero = hero };
    }
    return _state;
  }

  private static void ReleaseState(State state) {
    try {
      LeaveWallSlide(state);
    } finally {
      RestoreCheckTop(state);
    }
  }

  private static bool IsHoldingTowardWall(HeroController hero) {
    return (hero.wallSlidingL && hero.move_input < 0f) ||
           (hero.wallSlidingR && hero.move_input > 0f);
  }

  // Move the Superdash SD Check Top transform to half the hero collider
  // height so the FSM ray and wall cling share the same wall check.
  private static void ConfigureCheckTop(HeroController hero, State state) {
    if (state.CheckTop == null) {
      state.CheckTop = hero.transform.Find("SD Check Top");
    }
    if (state.CheckTop == null) {
      return;
    }
    if (!TryGetWallCheckWorldY(hero, out float worldY)) {
      return;
    }
    Vector3 topPosition = state.CheckTop.position;
    float localY = hero.transform
                       .InverseTransformPoint(
                           new Vector3(topPosition.x, worldY, topPosition.z))
                       .y;
    Vector3 localPosition = state.CheckTop.localPosition;
    if (!state.CheckTopModified) {
      state.CheckTopOriginalLocalPosition = localPosition;
    }
    localPosition.y = localY;
    state.CheckTop.localPosition = localPosition;
    state.CheckTopModified = true;
    state.CheckConfigured = true;
  }

  private static void RestoreCheckTop(State state) {
    if (!state.CheckTopModified) {
      return;
    }
    state.CheckTopModified = false;
    state.CheckConfigured = false;
    if (state.CheckTop != null) {
      state.CheckTop.localPosition = state.CheckTopOriginalLocalPosition;
      state.CheckTop = null;
    }
  }

  private static bool TryGetWallCheckWorldY(HeroController hero,
                                            out float worldY) {
    worldY = 0f;
    Collider2D box = ColliderField(hero);
    if (box == null) {
      return false;
    }
    Bounds bounds = box.bounds;
    worldY = bounds.min.y + bounds.size.y * WallCheckHeightFraction;
    return true;
  }

  private static bool HasWallSupport(HeroController hero, State state) {
    Vector2 origin;
    if (state.CheckConfigured && state.CheckTop != null) {
      origin = (Vector2)state.CheckTop.position;
    } else if (TryGetWallCheckWorldY(hero, out float worldY)) {
      Vector2 position = hero.transform.position;
      origin = new Vector2(position.x, worldY);
    } else {
      return false;
    }
    Vector2 direction = hero.wallSlidingL ? Vector2.left : Vector2.right;
    return Physics2D
               .Raycast(origin, direction, WallCheckDistance,
                        WallCheckLayerMask)
               .collider != null;
  }

  private static bool IsVanillaCharge(HeroControllerStates cState) {
    return cState != null && (cState.superDashOnWall || cState.superDashing ||
                              cState.freezeCharge);
  }

  // Hollow Knight's HeroController.FixedUpdate zeroes velocity while
  // superDashOnWall is set, so the mod must not overwrite it. Gravity stays
  // under the game until the charge ends.
  private static void SuspendForVanilla(State state) {
    StopSliding(state);
    state.Suspended = true;
  }

  private static void ResumeFromSuspend(State state) {
    state.Suspended = false;
    RestoreGravity(state);
  }

  private static void EnterWallSlide(State state) {
    state.WallSliding = true;
    ResetMotion(state);
  }

  private static void EnterCling(HeroController hero, State state) {
    Rigidbody2D rb2d = RigidbodyField(hero);
    state.ClingVelocityY = rb2d != null ? rb2d.linearVelocity.y : 0f;
    WallClingSound.Play();
  }

  private static void LeaveWallSlide(State state) {
    StopSliding(state);
    RestoreGravity(state);
  }

  private static void ResetMotion(State state) {
    state.ClingVelocityY = 0f;
    state.SlideVelocityY = 0f;
    state.StickTimer = 0f;
  }

  private static void StopSliding(State state) {
    state.WallSliding = false;
    state.Clinging = false;
    ResetMotion(state);
  }

  private static void SetVelocityY(Rigidbody2D rb2d, float y) {
    Vector2 velocity = rb2d.linearVelocity;
    velocity.y = y;
    rb2d.linearVelocity = velocity;
  }

  private static void RestoreGravity(State state) {
    if (!state.GravityDisabled) {
      return;
    }
    state.GravityDisabled = false;
    HeroController hero = state.Hero;
    if (hero == null) {
      return;
    }
    Rigidbody2D rb2d = RigidbodyField(hero);
    if (rb2d == null || rb2d.gravityScale > Mathf.Epsilon) {
      return;
    }
    SetGravity(hero, true);
  }

  internal static void OnAffectedByGravity(HeroController hero) {
    if (CallingGravity) {
      return;
    }
    State state = _state;
    if (state == null || !ReferenceEquals(state.Hero, hero) ||
        !state.GravityDisabled) {
      return;
    }
    state.GravityDisabled = false;
  }

  private static void EnsureGravityDisabled(HeroController hero, State state) {
    if (hero == null || state == null) {
      return;
    }
    HeroControllerStates cState = hero.cState;
    if (cState == null || cState.onConveyorV) {
      return;
    }
    Rigidbody2D rb2d = RigidbodyField(hero);
    if (rb2d == null || rb2d.gravityScale <= Mathf.Epsilon) {
      return;
    }
    SetGravity(hero, false);
    state.GravityDisabled = true;
  }

  private static void SetGravity(HeroController hero, bool gravityApplies) {
    CallingGravity = true;
    try {
      hero.AffectedByGravity(gravityApplies);
    } finally {
      CallingGravity = false;
    }
  }

  private static void SuppressWallslideAudio(HeroController hero) {
    if (PlayingWallslideClipField(hero)) {
      HeroAudioController audioController = AudioControllerField(hero);
      if (audioController != null) {
        audioController.StopSound(HeroSounds.WALLSLIDE);
      }
      PlayingWallslideClipField(hero) = false;
    }
    WallslideClipTimerField(hero) = 0f;
  }
}
}
