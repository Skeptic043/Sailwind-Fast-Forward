using System;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SailwindFastForward
{
    [BepInPlugin(Id, "Sailwind Fast Forward", "1.3.1")]
    [BepInProcess("Sailwind.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "local.sailwind.fastforward";
        private SpeedOwnership speed;
        private readonly HoldInput holdInput = new HoldInput();
        private SaveContinuation autosave;
        private readonly BackgroundExecution background = new BackgroundExecution(
            () => Application.runInBackground, value => Application.runInBackground = value);
        private PluginSettings settings;
        private Action resetHotkey;
        private Action<string> cancelInput;
        private Action saveError;
        private Harmony harmony;
        private AccessTools.FieldRef<SaveLoadManager, bool> saveBusy;
        private bool ready;
        private SpeedIndicator indicator;
        private IndicatorOverlay overlay;
        private ConfigurationManagerWindow configurationManager;
        private static Plugin instance;

        private void Awake()
        {
            instance = this;
            // Read the cycle switches on each press so Configuration Manager edits apply live.
            speed = new SpeedOwnership(value => settings.IncludedInCycle(value));
            resetHotkey = () => Cancel("reset hotkey");
            cancelInput = Cancel;
            saveError = () => Cancel("save error");
            autosave = new SaveContinuation(() => Cancel("save continuation unavailable"));
            settings = new PluginSettings(Config, message => Logger.LogWarning(message));
            indicator = new SpeedIndicator(message => Logger.LogWarning(message));
            overlay = gameObject.AddComponent<IndicatorOverlay>();
            overlay.Configure(DrawIndicator);
            settings.ShowIndicator.SettingChanged += (_, __) => SyncOverlay();
            configurationManager = new ConfigurationManagerWindow(() =>
                Chainloader.PluginInfos.TryGetValue(ConfigurationManagerWindow.PluginId, out var plugin) && plugin.Instance
                    ? plugin.Instance : null, message => Logger.LogWarning(message));
            try
            {
                var saveBusyField = AccessTools.Field(typeof(SaveLoadManager), "busy");
                if (saveBusyField == null || saveBusyField.FieldType != typeof(bool))
                    throw new MissingFieldException("SaveLoadManager.busy");
                saveBusy = AccessTools.FieldRefAccess<SaveLoadManager, bool>(saveBusyField);
                harmony = new Harmony(Id);
                // Pause captures the old scale synchronously; Update alone is too late.
                PatchBoundary(typeof(StartMenu), "GameToSettings", Type.EmptyTypes);
                // Catch save/load calls even when their work begins and ends between frames.
                PatchBoundary(typeof(SaveLoadManager), "SaveGame", new[] { typeof(bool) });
                PatchBoundary(typeof(SaveLoadManager), "LoadGame", new[] { typeof(int) });
                // Also covers pass-out/recovery, which calls FallAsleep before its fade.
                PatchBoundary(typeof(Sleep), "FallAsleep", Type.EmptyTypes);
                bool timerInstalled = SaveContinuation.TryInstall("Timer autosave hook", () =>
                {
                    var saveUpdate = AccessTools.DeclaredMethod(typeof(SaveLoadManager), "Update", Type.EmptyTypes);
                    if (saveUpdate == null) throw new MissingMethodException("SaveLoadManager.Update");
                    harmony.Patch(saveUpdate, transpiler: new HarmonyMethod(typeof(Plugin), nameof(MarkAutosave)));
                }, message => Logger.LogWarning(message));
                // A transpiler may run successfully before Harmony's patch application fails.
                autosave.SetTimerInstalled(timerInstalled);
                autosave.SetCoroutineSupport(SaveContinuation.TryInstall("Save coroutine error hook", () =>
                {
                    harmony.Patch(SaveCoroutine.FindMoveNext(typeof(SaveLoadManager)),
                        finalizer: new HarmonyMethod(typeof(Plugin), nameof(AfterSaveError)));
                }, message => Logger.LogWarning(message)));
                SceneManager.activeSceneChanged += OnActiveSceneChanged;
                SceneManager.sceneLoaded += OnSceneLoaded;
                ready = true;
                SyncOverlay();
                Logger.LogInfo($"Ready. {settings.Hotkey.Value} to cycle. {settings.ResetHotkey.Value} to return to 1x. Hold {settings.HoldHotkey.Value} for {settings.EffectiveHoldSpeed}x.");
            }
            catch (Exception error)
            {
                Logger.LogError($"Initialization failed. Fast-forward disabled: {error}");
                harmony?.UnpatchSelf();
                enabled = false;
            }
        }

        private void PatchBoundary(Type type, string name, Type[] arguments)
        {
            var method = AccessTools.DeclaredMethod(type, name, arguments);
            if (method == null)
                throw new MissingMethodException(type.FullName, name);
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeBoundary)),
                finalizer: type == typeof(SaveLoadManager) && name == "SaveGame"
                    ? new HarmonyMethod(typeof(Plugin), nameof(AfterSaveError)) : null);
        }

        private static void BeforeBoundary(MethodBase __originalMethod, object __instance)
        {
            if (instance == null || !instance.ready || instance.settings == null) return;
            if (__originalMethod.DeclaringType == typeof(SaveLoadManager) &&
                __originalMethod.Name == "SaveGame" && instance.autosave.TryEnterSave(instance.CanContinueHold(HardBlockReason() != null),
                    instance.saveBusy((SaveLoadManager)__instance))) return;
            if (__originalMethod.DeclaringType == typeof(Sleep) && __originalMethod.Name == "FallAsleep" &&
                !HoldPolicy.Blocks(HoldBoundary.SleepOrBed, instance.HoldIntent(HardBlockReason() != null))) return;
            instance.Cancel($"{__originalMethod.DeclaringType.Name}.{__originalMethod.Name}");
        }

        private static IEnumerable<CodeInstruction> MarkAutosave(IEnumerable<CodeInstruction> instructions)
        {
            var rewritten = AutosavePatch.Rewrite(instructions,
                AccessTools.DeclaredMethod(typeof(SaveLoadManager), "SaveGame", new[] { typeof(bool) }),
                AccessTools.DeclaredMethod(typeof(Plugin), nameof(SaveAutosave)), out string failure);
            instance?.autosave.SetTimerSupport(failure == null);
            if (failure != null)
                instance?.Logger.LogWarning($"Timer autosave layout changed ({failure}). Fast-forward remains available. All saves will cancel fast-forward, including held fast-forward. Report this warning if save continuation is needed.");
            return rewritten;
        }

        private static Exception AfterSaveError(Exception __exception) =>
            SaveErrorBoundary.Handle(__exception, instance?.saveError);

        private static void SaveAutosave(SaveLoadManager manager, bool compressed)
        {
            var plugin = instance;
            if (plugin == null || !plugin.ready)
            {
                manager.SaveGame(compressed);
                return;
            }
            bool alreadyBusy = plugin.saveBusy(manager);
            if (plugin.settings.CancelOnAutosave.Value) plugin.Cancel("timer autosave");
            plugin.autosave.Begin(!plugin.settings.CancelOnAutosave.Value && plugin.speed.Active && !alreadyBusy);
            try { manager.SaveGame(compressed); }
            catch (Exception error)
            {
                SaveErrorBoundary.Handle(error, plugin.saveError);
                throw;
            }
            finally { plugin.autosave.End(plugin.saveBusy(manager)); }
        }

        private static string HardBlockReason()
        {
            if (HoldPolicy.NativeSleepOwnsSpeed(GameState.sleeping, GameState.eyesFullyClosed)) return "native sleep";
            if (!GameState.playing) return "outside gameplay";
            if (GameState.currentlyLoading) return "save loading";
            if (GameState.justStarted || GameState.changingStartRegion) return "world transition";
            if (GameState.wasInSettingsMenu) return "settings menu";
            return null;
        }

        private string BlockReason(out bool? inventoryChecked)
        {
            inventoryChecked = null;
            string hardBlock = HardBlockReason();
            if (hardBlock != null) return hardBlock;
            // loadingScenes and loadingBoatLocalItems also describe routine island/boat streaming.
            bool? holdIntent = null;
            bool GetHoldIntent() => holdIntent ?? (holdIntent = HoldIntent(false)).Value;
            if ((GameState.sleeping || GameState.eyesFullyClosed || Sleep.timeskipSleep ||
                GameState.justWokeUp || GameState.inBed) && HoldPolicy.Blocks(HoldBoundary.SleepOrBed, GetHoldIntent())) return "sleep/bed";
            if (GameState.recovering && HoldPolicy.Blocks(HoldBoundary.Recovery, GetHoldIntent())) return "recovery";
            if (GameState.currentShipyard && HoldPolicy.Blocks(HoldBoundary.Shipyard, GetHoldIntent())) return "shipyard";
            if (EconomyUI.instance && EconomyUI.instance.uiActive && HoldPolicy.Blocks(HoldBoundary.Economy, GetHoldIntent())) return "economy menu";
            if (GameState.inCursorMenu)
            {
                bool inv = InventoryOpen();
                inventoryChecked = inv;
                if (ConfigurationManagerWindow.BlocksCursorMenu(true, inv, configurationManager.IsOpen(), NativeCursorMenuOpen()) &&
                    HoldPolicy.Blocks(HoldBoundary.CursorMenu, GetHoldIntent())) return "cursor menu";
            }
            var saveManager = SaveLoadManager.instance;
            if (!saveManager) return "save unavailable";
            bool busy = saveBusy(saveManager);
            if (autosave.BlocksBusySave(busy, settings.CancelOnAutosave.Value, busy && CanContinueHold(false)))
                return "save busy";
            return null;
        }

        private bool HoldIntent(bool hardBlocked) => settings != null && !hardBlocked && holdInput.HasIntent(Time.timeScale,
            speed.SelectedSpeed, Application.isFocused, settings.HoldHotkey.MainKey, settings.HoldHotkey.Modifiers,
            Input.GetKeyDown, Input.GetKey);

        private bool CanContinueHold(bool hardBlocked) => HoldPolicy.CanContinue(holdInput, speed, Time.timeScale,
            HotkeyInput.IsHeld(settings.HoldHotkey.MainKey, settings.HoldHotkey.Modifiers, Input.GetKey), hardBlocked);

        private static bool InventoryOpen() => PlayerNeedsUI.instance && PlayerNeedsUI.instance.IsActive();

        // These native cursor menus have no separate boundary above. An open config window
        // must not exempt a mission list, chart, or currency exchange behind it.
        private static bool NativeCursorMenuOpen() => GameState.inPortMissionList ||
            (MapTableCamera.instance && MapTableCamera.instance.currentMap) ||
            (CurrencyExchangeUI.instance && CurrencyExchangeUI.instance.uiActive);

        private static bool MovementRequested()
        {
            var controller = Refs.ovrController;
            if (!Application.isFocused || !controller || !controller.isActiveAndEnabled || !controller.EnableLinearMovement)
                return false;
            bool halted = false;
            controller.GetHaltUpdateMovement(ref halted);
            if (halted) return false;
            // Use the game's rebound locomotion controls, never world/boat velocity.
            return GameInput.GetKey(InputName.MoveUp) || GameInput.GetKey(InputName.MoveDown) ||
                GameInput.GetKey(InputName.MoveLeft) || GameInput.GetKey(InputName.MoveRight) ||
                GameInput.GetKey(InputName.Jump) ||
                Mathf.Abs(GameInput.GetPrimaryHorizontal()) > 0.1f || Mathf.Abs(GameInput.GetPrimaryVertical()) > 0.1f;
        }

        private void Update()
        {
            if (!ready) return;
            if (settings.ShowIndicator.Value)
                indicator.Update(!GameState.playing || GameState.currentlyLoading ||
                    GameState.justStarted || GameState.changingStartRegion,
                    settings.IndicatorBackground.Value == IndicatorBackground.Scroll);
            try
            {
                int effectiveMax = settings.EffectiveMaxSpeed;
                int effectiveHold = settings.EffectiveHoldSpeed;
                bool focused = Application.isFocused;
                bool cycleMainDown = focused && settings.Hotkey.MainKey != KeyCode.None && Input.GetKeyDown(settings.Hotkey.MainKey);
                if (!speed.Active && !holdInput.Active)
                {
                    bool holdMainHeld = settings.HoldHotkey.MainKey != KeyCode.None && Input.GetKey(settings.HoldHotkey.MainKey);
                    bool resetMainDown = focused && settings.ResetHotkey.MainKey != KeyCode.None && Input.GetKeyDown(settings.ResetHotkey.MainKey);
                    if (!holdMainHeld && !cycleMainDown && !resetMainDown)
                    {
                        holdInput.TickIdle(settings.HoldHotkey.Value, effectiveHold);
                        return;
                    }
                }
                string reason = BlockReason(out bool? inventoryChecked);
                bool needActivityLimit = reason == null && !holdInput.Active && (speed.Active || cycleMainDown);
                bool inventory = needActivityLimit && (inventoryChecked ?? InventoryOpen());
                bool moving = needActivityLimit && !inventory && MovementRequested();
                int effectiveMaximum = (inventory || moving)
                    ? Math.Min(effectiveMax, settings.EffectiveMovementInventoryMaxSpeed) : effectiveMax;
                float previous = Time.timeScale;
                var action = holdInput.Dispatch(speed, previous, effectiveMax, effectiveMaximum, focused, reason,
                    settings.Hotkey, settings.ResetHotkey, settings.HoldHotkey, effectiveHold,
                    Input.GetKeyDown, Input.GetKey, cancelInput, resetHotkey);
                if (action == SpeedInputAction.Limit)
                    ApplySelectedSpeed(previous, inventory ? "inventory speed limit" : "movement speed limit");
                else if (action == SpeedInputAction.Cycle)
                    ApplySelectedSpeed(previous, "hotkey");
                else if (action == SpeedInputAction.Hold)
                    ApplySelectedSpeed(previous, "hold hotkey");
                else if (action == SpeedInputAction.Unavailable)
                    Logger.LogInfo($"Fast-forward unavailable at native/external scale {Time.timeScale}.");
            }
            catch (Exception error)
            {
                Cancel("runtime error");
                Logger.LogError($"Fast-forward disabled: {error}");
                enabled = false;
            }
        }

        private void ApplySelectedSpeed(float previous, string reason)
        {
            Time.timeScale = speed.SelectedSpeed;
            if (speed.Active) background.Enable();
            else background.Restore();
            SyncOverlay();
            Logger.LogInfo($"{previous}x -> {Time.timeScale}x ({reason})");
            LogNeeds();
        }

        private void Cancel(string reason)
        {
            holdInput.Invalidate();
            autosave?.Reset();
            if (!speed.Active) return;
            float previous = Time.timeScale;
            if (speed.Release(previous, HoldPolicy.NativeSleepOwnsSpeed(GameState.sleeping, GameState.eyesFullyClosed)))
                Time.timeScale = 1f;
            background.Restore();
            SyncOverlay();
            Logger.LogInfo($"Fast-forward off ({reason}). Scale {previous} -> {Time.timeScale}.");
            LogNeeds();
        }

        private void LogNeeds()
        {
            if (!GameState.playing || !Sun.sun || !PlayerNeeds.instance) return;
            Logger.LogDebug($"Needs: realSeconds={Time.realtimeSinceStartup:F1}, day={GameState.day}, hour={Sun.sun.globalTime:F3}, " +
                $"food={PlayerNeeds.food:F2}, water={PlayerNeeds.water:F2}, rest={PlayerNeeds.sleep:F2}, " +
                $"sunRate={Sun.sun.timescale:F5}, godMode={PlayerNeeds.instance.godMode}.");
        }

        private void SyncOverlay()
        {
            if (overlay) overlay.enabled = ready && speed.Active && settings != null && settings.ShowIndicator.Value;
        }

        private void DrawIndicator()
        {
            if (!ready || !speed.Active || Time.timeScale != speed.SelectedSpeed || !settings.ShowIndicator.Value) return;
            indicator.Draw(speed.SelectedSpeed, settings.IndicatorScale.Value, settings.IndicatorBackground.Value);
        }

        private void OnActiveSceneChanged(Scene previous, Scene next)
        {
            indicator?.Invalidate();
            Cancel("active scene changed");
        }
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                indicator?.Invalidate();
                Cancel("world scene loaded");
            }
        }
        private void OnApplicationQuit() => Cancel("quit");
        private void OnDisable() => Cancel("plugin disabled");

        private void OnDestroy()
        {
            ready = false;
            if (overlay)
            {
                overlay.enabled = false;
                Destroy(overlay);
                overlay = null;
            }
            indicator?.Dispose();
            Cancel("plugin destroyed");
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            harmony?.UnpatchSelf();
            if (instance == this) instance = null;
        }
    }
}
