using Microsoft.Xna.Framework.Input;
using System.Collections.Generic;

namespace RelaUI.Input
{
    // tracks a hotkey that can be held down and repeated
    public class HeldHotkey
    {
        private readonly HotkeyManager Hotkeys;
        private readonly string Name;
        private readonly string Source;
        private readonly Keys[] Fallback;

        private List<List<Keys>> Strokes = new List<List<Keys>>();

        private float HeldTime = 0f;
        private float NextRepeatTime = 0f;

        public bool IsHeld { get; private set; }
        public bool PressedThisFrame { get; private set; }
        public bool RepeatedThisFrame { get; private set; }

        public bool CaptureInput { get; set; } = true;

        public float RepeatDelayMS = 500f; // time before the first repeat 
        public float RepeatIntervalMS = 50f;

        public bool IsBound => Strokes.Count > 0;

        public HeldHotkey(HotkeyManager hotkeys, string name, string source, params Keys[] fallback)
        {
            Hotkeys = hotkeys;
            Name = name;
            Source = source;
            Fallback = fallback ?? new Keys[0];
            RefreshStrokes();
        }

        public void RefreshStrokes()
        {
            Strokes = Hotkeys.GetHotkeyStrokes(Name, Source, Fallback);
            ResetRepeat();
        }

        public void ResetRepeat()
        {
            HeldTime = 0f;
            NextRepeatTime = RepeatDelayMS;
            PressedThisFrame = false;
            RepeatedThisFrame = false;
        }

        public void Update(float elapsedms, InputManager input)
        {
            PressedThisFrame = false;
            RepeatedThisFrame = false;
            IsHeld = false;

            bool held = false;
            bool pressed = false;

            foreach (List<Keys> stroke in Strokes)
            {
                bool strokeHeld = true;
                bool strokePressed = false;

                foreach (Keys key in stroke)
                {
                    if (!input.KeyDown(key))
                    {
                        strokeHeld = false;
                        break;
                    }

                    if (input.KeyPressed(key))
                        strokePressed = true;
                }

                if (!strokeHeld)
                    continue;

                held = true;
                if (strokePressed)
                    pressed = true;

                if (CaptureInput)
                {
                    foreach (Keys key in stroke)
                        input.CaptureInput(key);
                }
            }

            IsHeld = held;

            if (pressed)
            {
                PressedThisFrame = true;
                HeldTime = 0f;
                NextRepeatTime = RepeatDelayMS;
                return;
            }

            if (!held)
            {
                HeldTime = 0f;
                NextRepeatTime = RepeatDelayMS;
                return;
            }

            HeldTime += elapsedms;
            if (RepeatIntervalMS > 0f && HeldTime >= NextRepeatTime)
            {
                RepeatedThisFrame = true;
                NextRepeatTime = HeldTime + RepeatIntervalMS;
            }
        }
    }
}
