using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MachWorks.MouseAim
{
    [BepInPlugin(Id, "Mouse Aim", "1.2.0")]
    public sealed class MouseAimPlugin : BaseUnityPlugin
    {
        const string Id = "com.machworks.mouseaim";
        static MouseAimPlugin instance;
        Harmony patches;
        ConfigEntry<bool> enabledAim, invert, pauseOnGround;
        AimKey[] bindings;
        AimSettings settings;
        AirportInspector airport;
        bool atAirport, taxi, grounded;
        float checkGroundAt, steering, runwayLimit = 1f;
        ConfigEntry<float> sensitivity, bank, response, size;
        readonly Instructor instructor = new Instructor();
        readonly AimCamera view = new AimCamera();
        readonly Sight sight = new Sight();
        CameraController cameraRig;
        PlaneController pilot;
        PlaneContainer aircraft;
        bool flying, captured, looking, ignoreDelta, ready;
        CursorLockMode previousLock;
        bool previousVisible;


        void Awake()
        {
            enabledAim = Config.Bind("Controls", "Enabled", true, "Use mouse aim in the normal chase camera.");
            pauseOnGround = Config.Bind("Controls", "PauseAtTaxiSpeed", true,
                "Release the pointer and suspend aim when slow on the ground, including at fuel stops.");
            bindings = new[] {
                new AimKey(Config, "Toggle", "Toggle aim", "F8"),
                new AimKey(Config, "Pointer", "Release cursor", "LeftAlt"),
                new AimKey(Config, "FreeLook", "Free look", "C"),
                new AimKey(Config, "Zoom", "Zoom", "rightButton"),
                new AimKey(Config, "Recenter", "Recenter aim", "middleButton")
            };
            invert = Config.Bind("Controls", "InvertY", false, "Move the mouse down to aim up.");
            sensitivity = FloatSetting("Controls", "Sensitivity", .095f, .01f, .5f, "Degrees per mouse count.");
            bank = FloatSetting("Instructor", "MaxBank", 68f, 15f, 85f, "Maximum requested bank angle in degrees.");
            response = FloatSetting("Instructor", "Response", 1f, .5f, 1.45f, "Steering response multiplier.");
            size = FloatSetting("Display", "SightScale", 1f, .6f, 2f, "Size of the aim and nose markers.");
            instance = this;
            try
            {
                patches = new Harmony(Id);
                patches.Patch(AccessTools.DeclaredMethod(typeof(PlaneController), "FixedUpdate"),
                    prefix: Hook(nameof(BeforePhysics)), finalizer: Hook(nameof(AfterPhysics)));
                patches.Patch(AccessTools.DeclaredMethod(typeof(CameraController), "LateFixedUpdate"),
                    postfix: Hook(nameof(TrackCamera)));
                patches.Patch(AccessTools.DeclaredMethod(typeof(MouseFlightControls), "Update"),
                    prefix: Hook(nameof(AllowStockMouse)));
                patches.Patch(AccessTools.DeclaredMethod(typeof(PlaneController), "ResetController"),
                    prefix: Hook(nameof(ResetFlight)));
                patches.Patch(AccessTools.DeclaredMethod(typeof(AirportInspector), "SetEnabled"),
                    postfix: Hook(nameof(AirportChanged)));
                patches.Patch(AccessTools.DeclaredMethod(typeof(SettingsPanel), "OpenPanel"),
                    prefix: Hook(nameof(AddSettings)));
                patches.Patch(AccessTools.DeclaredMethod(typeof(InputManager), "ResetAllKeybinds"),
                    postfix: Hook(nameof(Defaults)));
                ready = true;
                Logger.LogInfo("Mouse Aim 1.2 ready. Controls are in the bindings list.");
            }
            catch (Exception error)
            {
                patches?.UnpatchSelf();
                Logger.LogError("Cannot attach to this flight controller. " + error);
            }
        }

        ConfigEntry<float> FloatSetting(string section, string name, float value, float min, float max,
            string description) => Config.Bind(section, name, value,
                new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));
        static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(MouseAimPlugin), name);
        static void AddSettings(SettingsPanel __instance)
        {
            var mod = instance;
            if (!mod || !mod.ready || !__instance.cursorSpeed || __instance.cursorSpeed.GetComponentInParent<AimSettings>(true)) return;
            try
            {
                mod.settings = __instance.cursorSpeed.transform.parent.parent.gameObject.AddComponent<AimSettings>();
                mod.settings.Build(__instance, mod.bindings, mod.enabledAim, mod.sensitivity, mod.pauseOnGround);
            }
            catch (Exception ex) { mod.Logger.LogError("Could not add mouse aim bindings. " + ex); }
        }

        static void Defaults()
        {
            if (!instance) return;
            foreach (var binding in instance.bindings) binding.Reset();
            instance.sensitivity.Value = .095f;
            instance.pauseOnGround.Value = true;
            if (instance.settings) instance.settings.Refresh();
        }

        // Use the same availability flag the game passes to its airport services panel.
        static void AirportChanged(AirportInspector __instance, bool __0)
        {
            if (!instance) return;
            instance.airport = __instance;
            instance.atAirport = __0;
        }

        bool OnRunway()
        {
            runwayLimit = 1f;
            if (!pauseOnGround.Value) return taxi = false;
            if (airport && atAirport) return taxi = true;
            float speed = aircraft.GetVelocityMagintude();
            if (speed >= 35f) return taxi = false;
            // Some sandbox runways do not have services. Only query the (expensive) bounds at
            // taxi speeds, and keep the low-speed aircraft controllable while it is airborne.
            if (Time.unscaledTime >= checkGroundAt)
            {
                checkGroundAt = Time.unscaledTime + .08f;
                grounded = aircraft.IsGrounded();
            }
            if (!grounded) return taxi = false;
            // Gradually return control to the pilot as the wheels slow down.
            runwayLimit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 35f, speed));
            return taxi = speed < (taxi ? 27f : 25f);
        }
        bool CanFly()
        {
            if (!ready || !isActiveAndEnabled || !Application.isFocused || Time.timeScale <= .001f ||
                GameManager.gameMode != GameMode.Flying || !CameraController.cam || Mouse.current == null) return false;
            var gm = GameManager.Instance;
            var input = InputManager.Instance;
            if (!gm || gm.inMenu || gm.Loading || gm.modalsOpen || !input || input.currentInputBlocker ||
                input.CurrentControlScheme != ControlScheme.KeyboardAndMouse) return false;
            if (!cameraRig || cameraRig.gameObject != CameraController.cam.gameObject)
                cameraRig = CameraController.cam.GetComponent<CameraController>();
            if (!cameraRig || !cameraRig.isActiveAndEnabled || cameraRig.cameraMode != CameraMode.Normal ||
                (cameraRig.flyingUIController && (cameraRig.flyingUIController.UIOpen ||
                cameraRig.flyingUIController.lockUI))) return false;
            var p = cameraRig.targetObject;
            if (!p || !p.FlightModeInitialized) return false;
            if (p != aircraft || !pilot)
            {
                StopFlight();
                taxi = grounded = false;
                checkGroundAt = 0f;
                aircraft = p;
                pilot = aircraft.GetComponent<PlaneController>();
            }
            return pilot && pilot.isActiveAndEnabled && !pilot.Exploded && p.Forward.sqrMagnitude > .5f;
        }

        void LateUpdate()
        {
            if (!CanFly()) { StopFlight(); return; }
            var mouse = Mouse.current;
            if (bindings[0].Pressed) enabledAim.Value = !enabledAim.Value;
            if (!enabledAim.Value) { StopFlight(); return; }
            float dt = Time.unscaledDeltaTime;
            if (OnRunway())
            {
                // The pointer and controls are available immediately, even during the camera blend.
                if (flying)
                {
                    ReleasePointer();
                    flying = looking = false;
                    steering = 0f;
                    view.Begin(CameraController.cam, aircraft.transform.position, true);
                }
                if (view.Active) view.ReturnToGame(aircraft.transform.position, dt);
                sight.FadeOut(dt);
                return;
            }

            if (!flying)
            {
                view.Begin(CameraController.cam, aircraft.transform.position, false);
                view.Acquire(aircraft.Forward);
                instructor.Reset();
                flying = true;
            }
            steering = Mathf.MoveTowards(steering, runwayLimit, dt / .24f);

            if (bindings[1].Held) ReleasePointer();
            else CapturePointer();

            // Cursor visibility and free look are independent. Alt+C pans the camera
            // while the cursor is free, with no change to the world-space aim point.
            looking = bindings[2].Held;
            bool zoom = captured && !looking && bindings[3].Held;
            bool recenter = captured && !looking && bindings[4].Pressed;
            if (recenter) view.Acquire(aircraft.Forward);
            Vector2 delta = (captured || looking) && !ignoreDelta && !recenter
                ? mouse.delta.ReadValue() : Vector2.zero;
            if (invert.Value) delta.y = -delta.y;
            ignoreDelta = false;
            view.Move(delta * (sensitivity.Value * (zoom ? .55f : 1f)), looking,
                captured ? mouse.scroll.ReadValue().y : 0f, aircraft.helicopter >= .5f);
            view.Follow(aircraft, dt, zoom);
            sight.Draw(CameraController.cam, aircraft.Forward, view.Aim, size.Value, captured && !looking,
                Mathf.Clamp01(view.Progress * 1.5f));
        }

        void CapturePointer()
        {
            if (!captured)
            {
                previousVisible = Cursor.visible;
                previousLock = Cursor.lockState;
                captured = true;
                ignoreDelta = true;
            }
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.visible) Cursor.visible = false;
        }

        void ReleasePointer()
        {
            if (!captured) return;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
            captured = false;
        }

        void StopFlight()
        {
            ReleasePointer();
            sight.Hide();
            view.Release();
            steering = 0f;
            flying = looking = false;
        }

        static void TrackCamera(CameraController __instance)
        {
            if (instance && instance.view.Active && instance.cameraRig == __instance && instance.aircraft &&
                __instance.cameraMode == CameraMode.Normal)
                instance.view.StockCamera(CameraController.cam, instance.aircraft.transform.position);
        }

        static bool AllowStockMouse() => !instance || !instance.flying;
        static void ResetFlight()
        {
            if (!instance) return;
            instance.StopFlight();
            instance.airport = null;
            instance.taxi = instance.atAirport = instance.grounded = false;
            instance.checkGroundAt = 0f;
        }
        void OnApplicationFocus(bool focused) { if (!focused) StopFlight(); }
        void OnDisable() => StopFlight();
        void OnDestroy()
        {
            StopFlight();
            patches?.UnpatchSelf();
            instance = null;
            sight.Dispose();
        }

        // The game samples all three axes for both the animated surfaces and its aerodynamic
        // controls inside FixedUpdate. Scope the substitutions to that call, including on exceptions.
        struct SavedInput
        {
            public InputManager input;
            public GameManager manager;
            public bool auto;
            public float roll, pitch, rudder, smooth, planeStabilizer;
        }

        static void BeforePhysics(PlaneController __instance, PlaneContainer ___container,
            Rigidbody ___rb, InputManager ___inputManager, ref float ___rudderInput,
            ref float ___rudderInputSmooth, out SavedInput __state)
        {
            __state = default;
            var mod = instance;
            if (!mod || !mod.flying || __instance != mod.pilot || !___rb || !___inputManager ||
                !mod.CanFly() || !mod.flying || ___container != mod.aircraft ||
                (mod.pauseOnGround.Value && mod.airport && mod.atAirport)) return;
            var gm = GameManager.Instance;
            Vector3 axes = mod.instructor.Fly(__instance, ___container, ___rb, ___inputManager,
                mod.view.Aim, mod.bank.Value, mod.response.Value, out float extraYaw);
            if (!(axes.sqrMagnitude < 16f)) { mod.instructor.Reset(); return; }
            axes = Vector3.Lerp(new Vector3(___inputManager.rollInput, ___inputManager.pitchInput,
                ___inputManager.yawInput), axes, mod.steering);
            if (extraYaw > 0f)
                ___rb.AddTorque(___container.transform.up * (axes.z * extraYaw), ForceMode.Acceleration);

            __state = new SavedInput { input = ___inputManager, manager = gm, auto = gm.autoSteer,
                roll = ___inputManager.rollInput, pitch = ___inputManager.pitchInput,
                rudder = ___rudderInput, smooth = ___rudderInputSmooth,
                planeStabilizer = __instance.stablisationForce };
            // On mixed rotor/jet builds the fixed-wing stabilizer tries to point the
            // nose straight up in a vertical climb. Keep the helicopter stabilizer.
            if (___container.helicopter >= .5f)
                __instance.stablisationForce *= 1f - mod.steering;
            // The built-in assistant also turns and levels the aircraft, so avoid double steering.
            gm.autoSteer = false;
            ___inputManager.rollInput = axes.x;
            ___inputManager.pitchInput = axes.y;
            ___rudderInput = ___rudderInputSmooth = axes.z;
        }

        static void AfterPhysics(PlaneController __instance, SavedInput __state,
            ref float ___rudderInput, ref float ___rudderInputSmooth)
        {
            if (ReferenceEquals(__state.input, null)) return;
            __state.manager.autoSteer = __state.auto;
            __instance.stablisationForce = __state.planeStabilizer;
            __state.input.rollInput = __state.roll;
            __state.input.pitchInput = __state.pitch;
            ___rudderInput = __state.rudder;
            ___rudderInputSmooth = __state.smooth;
        }
    }
}




