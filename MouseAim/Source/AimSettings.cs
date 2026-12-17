using System;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using Rebind = UnityEngine.InputSystem.InputActionRebindingExtensions.RebindingOperation;

namespace MachWorks.MouseAim
{
    internal sealed class AimKey
    {
        readonly ConfigEntry<string> value;
        readonly string fallback;
        Key key;
        string button;
        public readonly string Title;

        public AimKey(ConfigFile config, string entry, string title, string initial)
        {
            Title = title;
            fallback = initial;
            value = config.Bind("Controls", entry, initial, title + ". Change in the game's bindings list.");
            value.SettingChanged += (_, __) => Read();
            Read();
        }

        // Keep keyboard names compatible with the previous version's Key entries.
        void Read()
        {
            button = null;
            string name = value.Value;
            if (name == "rightButton" || name == "middleButton" || name == "forwardButton" ||
                name == "backButton" || name == "leftButton")
            {
                key = Key.None;
                button = name;
            }
            else if (!Enum.TryParse(name, true, out key) || !Enum.IsDefined(typeof(Key), key))
                value.Value = fallback;
        }

        ButtonControl Control
        {
            get
            {
                if (button != null) return Mouse.current?[button] as ButtonControl;
                return key != Key.None ? Keyboard.current?[key] : null;
            }
        }

        public bool Held => Control?.isPressed == true ||
            (key == Key.LeftAlt && Keyboard.current?.rightAltKey.isPressed == true);
        public bool Pressed => Control?.wasPressedThisFrame == true;
        public void Reset() => value.Value = fallback;
        public void Assign(InputControl control)
        {
            if (control is KeyControl k) value.Value = k.keyCode.ToString();
            else if (control is ButtonControl && control.device is Mouse) value.Value = control.name;
        }

        public string Display()
        {
            if (key == Key.LeftAlt) return "Alt";
            switch (button)
            {
                case "rightButton": return "Right mouse";
                case "middleButton": return "Middle mouse";
                case "leftButton": return "Left mouse";
                case "forwardButton": return "Mouse 5";
                case "backButton": return "Mouse 4";
                default: return Control?.displayName ?? value.Value;
            }
        }
    }

    // Lives on the existing bindings content. No extra canvas or input handler in flight.
    internal sealed class AimSettings : MonoBehaviour
    {
        AimKey[] keys;
        TMP_Text[] labels;
        ConfigEntry<float> sensitivity;
        ConfigEntry<bool> enabledAim, pauseOnGround;
        Slider slider;
        Toggle toggle, groundToggle;
        TMP_Text amount;
        Rebind listening;
        int index = -1;
        bool built;
        const float Normal = .095f;

        public void Build(SettingsPanel panel, AimKey[] bindings, ConfigEntry<bool> on,
            ConfigEntry<float> speed, ConfigEntry<bool> ground)
        {
            keys = bindings;
            enabledAim = on;
            pauseOnGround = ground;
            sensitivity = speed;
            labels = new TMP_Text[keys.Length];
            Transform content = panel.cursorSpeed.transform.parent.parent;
            Transform keyboard = content.Find("Keyboard bindings");
            Transform row = keyboard.Find("OpenMap") ?? keyboard.GetChild(0);
            Transform header = content.GetChild(keyboard.GetSiblingIndex() - 1);
            int insert = content.Find("ResetTodefaults").GetSiblingIndex() + 1;
            // Clone inactive so the copies never subscribe to the stock actions or localization.
            var staging = new GameObject("Mouse aim templates", typeof(RectTransform));
            staging.SetActive(false);
            Transform Copy(Transform source, string title)
            {
                var copy = Instantiate(source, staging.transform, false);
                copy.name = "Mouse Aim - " + title;
                copy.gameObject.SetActive(false);
                foreach (var l in copy.GetComponentsInChildren<TextLocaliserUI>(true)) DestroyImmediate(l);
                copy.GetComponentInChildren<TMP_Text>(true).text = title;
                copy.SetParent(content, false);
                copy.SetSiblingIndex(insert++);
                return copy;
            }

            Toggle AddSwitch(string title, ConfigEntry<bool> option)
            {
                var check = Copy(panel.autoSteerToggle.transform.parent, title);
                var control = check.GetComponentInChildren<Toggle>(true);
                control.onValueChanged = new Toggle.ToggleEvent();
                control.onValueChanged.AddListener(v => option.Value = v);
                check.gameObject.SetActive(true);
                return control;
            }

            try
            {
                Copy(header, "Mouse Aim").gameObject.SetActive(true);
                toggle = AddSwitch("Enable mouse aim", enabledAim);
                groundToggle = AddSwitch("Pause at taxi speed", pauseOnGround);

                var line = Copy(panel.cursorSpeed.transform.parent, "Sensitivity");
                slider = line.GetComponentInChildren<Slider>(true);
                amount = line.GetComponentInChildren<TMP_Text>(true);
                amount.enableAutoSizing = true;
                amount.fontSizeMin = 14f;
                amount.fontSizeMax = 25f;
                slider.onValueChanged = new Slider.SliderEvent();
                slider.wholeNumbers = false;
                slider.minValue = 0f;
                slider.maxValue = 1f;
                slider.onValueChanged.AddListener(position =>
                {
                    // Log scale gives fine control for high-DPI mice without limiting fast turns.
                    float ratio = .01f * Mathf.Pow(50f, position) / Normal;
                    sensitivity.Value = Mathf.Clamp(Mathf.Round(ratio * 100f) * Normal * .01f, .01f, .5f);
                    ShowSpeed();
                });
                line.gameObject.SetActive(true);

                for (int i = 0; i < keys.Length; i++)
                {
                    int slot = i;
                    var item = Copy(row, keys[i].Title);
                    ((RectTransform)item).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 45f);
                    var caption = item.Find("KeyName") as RectTransform;
                    caption.anchoredPosition += new Vector2(8f, 0f);
                    var original = item.GetComponentInChildren<RebindButton>(true);
                    var button = original.GetComponent<Button>();
                    var value = original.text;
                    labels[i] = value;
                    original.icon.gameObject.SetActive(false);
                    value.gameObject.SetActive(true);
                    DestroyImmediate(original);
                    button.onClick = new Button.ButtonClickedEvent();
                    button.onClick.AddListener(() => Listen(slot));
                    item.gameObject.SetActive(true);
                }

                built = true;
                Refresh();
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)content);
            }
            finally { Destroy(staging); }
        }

        void ShowSpeed()
        {
            amount.text = "Sensitivity  " + Mathf.RoundToInt(sensitivity.Value * 100f / Normal) + "%";
        }

        void Update()
        {
            if (listening == null || Mouse.current == null) return;
            // Read the physical buttons directly. Unity excludes pointer events while its
            // rebinder is listening in this menu. Left click remains available to cancel.
            var mouse = Mouse.current;
            ButtonControl button = mouse.rightButton.wasPressedThisFrame ? mouse.rightButton :
                mouse.middleButton.wasPressedThisFrame ? mouse.middleButton :
                mouse.forwardButton.wasPressedThisFrame ? mouse.forwardButton :
                mouse.backButton.wasPressedThisFrame ? mouse.backButton : null;
            if (button != null) keys[index].Assign(button);
            if (button != null || mouse.leftButton.wasPressedThisFrame) listening.Cancel();
        }

        void Listen(int slot)
        {
            if (listening != null) listening.Cancel();
            index = slot;
            labels[index].text = "Press a key...";
            // Stock rebinders exclude all mouse buttons. Listen on this row alone so players
            // can also reassign zoom or recenter to a physical mouse button.
            listening = new Rebind()
                .WithExpectedControlType("Button")
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithMatchingEventsBeingSuppressed()
                .OnMatchWaitForAnother(.08f)
                .OnApplyBinding((op, _) => keys[slot].Assign(op.selectedControl))
                .OnCancel(Finish)
                .OnComplete(Finish);
            listening.Start();
        }

        void Finish(Rebind op)
        {
            if (index >= 0 && labels[index]) labels[index].text = keys[index].Display();
            listening = null;
            index = -1;
            op.Dispose();
        }

        public void Refresh()
        {
            if (!built) return;
            listening?.Cancel();
            slider.SetValueWithoutNotify(Mathf.Log(sensitivity.Value / .01f, 50f));
            ShowSpeed();
            toggle.SetIsOnWithoutNotify(enabledAim.Value);
            groundToggle.SetIsOnWithoutNotify(pauseOnGround.Value);
            for (int i = 0; i < keys.Length; i++) labels[i].text = keys[i].Display();
        }

        void OnEnable() => Refresh();
        void OnDisable() => listening?.Cancel();
        void OnDestroy() => listening?.Dispose();
    }
}

