using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json;
using RelaUI.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RelaUI.Input
{
    public class HotkeyManager
    {
        public Action<string> ErrorLogCallback;

        public Dictionary<Keys, HotkeyTreeNode> StrokeTree = new Dictionary<Keys, HotkeyTreeNode>();
        public Dictionary<string, Dictionary<string, Func<float, InputManager, Keys[], int, bool>>> HotkeyFunctions = new Dictionary<string, Dictionary<string, Func<float, InputManager, Keys[], int, bool>>>();
        // note: if a hotkeyfunction returns true, it means that we will stop
        // further execution of hotkeys on that stroke. This allows you to make it so
        // hotkeys do not both go off, but can instead happen contextually
        // e.g. A and B are on ctrl-T
        // user hits ctrl-T, A fires first and checks if user has a unit selected
        // they do: A returns true, B never fires
        // they don't: A returns false, B fires

        public List<HotkeySave> Profile = new List<HotkeySave>();

        private const int MaxScratchStrokes = 4;
        private readonly Stack<List<Keys>> ScratchStrokes = new Stack<List<Keys>>();
        // the profile is loaded from file and used to find what Stroke to use for a given command
        // Strokes that are not found in the Profile will be stored in the empty list (List<Keys>(){ })

        private Keys[] ActiveStroke = new Keys[8];
        private int ActiveStrokeCount = 0;
        private Keys[] ActiveStrokeSorted = new Keys[8];
        private readonly Keys[] SingleKeyStroke = new Keys[1];


        public HotkeyManager(Action<string> errorLogCallback = null)
        {
            ErrorLogCallback = errorLogCallback;
        }

        public void Register(string name, string source, Func<float, InputManager, Keys[], int, bool> func)
        {
            List<List<Keys>> stroke = new List<List<Keys>>();
            // try to get strokes from Profile, throw error if not found or if could not translate to strokes
            HotkeySave prof = FindInProfile(name, source);
            if (prof == null)
            {
                //ConsoleManager.Log(eLogType.ERROR, "HotkeyManager", "Failed to find binding for '" + name + "' from '" + source + "'.", null);
                stroke.Add(new List<Keys>());
                // make default profile
                Profile.Add(new HotkeySave(name, source, new List<string>() { "" }));
            }
            else
            {
                try
                {
                    stroke = prof.GetStroke();
                }
                catch (Exception e)
                {
                    if (ErrorLogCallback != null)
                        ErrorLogCallback("Failed to read binding for '" + name + "' from '" + source + "': " + e.Message);
                    stroke.Add(new List<Keys>());
                }
            }
            for (int i = 0; i < stroke.Count; i++)
            {
                stroke[i] = SortKeys(stroke[i]);
            }
            foreach (List<Keys> s in stroke)
            {
                if (s.Count <= 0)
                    continue; // skip empty hotkeys...
                AddStroke(s.ToArray(), s.Count, new HotkeyResult(name, source));
            }

            // add function
            if (!HotkeyFunctions.ContainsKey(source))
                HotkeyFunctions.Add(source, new Dictionary<string, Func<float, InputManager, Keys[], int, bool>>());
            Dictionary<string, Func<float, InputManager, Keys[], int, bool>> innerHotkeyFunctions = HotkeyFunctions[source];
            if (!innerHotkeyFunctions.ContainsKey(name))
                innerHotkeyFunctions.Add(name, func);
            else
                innerHotkeyFunctions[name] = func;
        }

        public void Unregister(string name, string source)
        {
            // note if name passed in is string.empty, all hotkeys from [source] will be removed
            foreach (HotkeyTreeNode node in StrokeTree.Values)
                node.Unregister(name, source);
        }

        public HotkeySave FindInProfile(string name, string source)
        {
            HotkeySave found = null;
            foreach (HotkeySave h in Profile)
            {
                if (h.Name == name && h.Source == source)
                {
                    found = h;
                    break;
                }
            }
            return found;
        }

        public bool IsBound(string name, string source)
        {
            HotkeySave hotkey = FindInProfile(name, source);
            if (hotkey == null || hotkey.Stroke == null)
                return false;

            for (int i = 0; i < hotkey.Stroke.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(hotkey.Stroke[i]))
                    return true;
            }

            return false;
        }

        public List<List<Keys>> GetHotkeyStrokes(string name, string source, params Keys[] fallback)
        {
            HotkeySave hotkey = FindInProfile(name, source);
            List<List<Keys>> strokes = new List<List<Keys>>();

            if (hotkey == null || hotkey.Stroke == null)
            {
                if (fallback != null)
                {
                    foreach (Keys key in fallback)
                        strokes.Add(new List<Keys>() { key });
                }

                return strokes;
            }

            foreach (List<Keys> stroke in hotkey.GetStroke())
            {
                if (stroke.Count > 0)
                    strokes.Add(stroke);
            }

            return strokes;
        }

        public bool IsHotkeyDown(string name, string source, InputManager input, params Keys[] fallback)
        {
            foreach (List<Keys> stroke in GetHotkeyStrokes(name, source, fallback))
            {
                bool held = true;
                foreach (Keys key in stroke)
                {
                    if (!input.KeyDown(key))
                    {
                        held = false;
                        break;
                    }
                }

                if (held)
                    return true;
            }

            return false;
        }

        public bool IsHotkeyPressed(string name, string source, InputManager input, params Keys[] fallback)
        {
            foreach (List<Keys> stroke in GetHotkeyStrokes(name, source, fallback))
            {
                bool held = true;
                bool pressed = false;
                foreach (Keys key in stroke)
                {
                    if (!input.KeyDown(key))
                    {
                        held = false;
                        break;
                    }

                    if (input.KeyPressed(key))
                        pressed = true;
                }

                if (held && pressed)
                    return true;
            }

            return false;
        }

        public bool IsHotkeyFresh(string name, string source, InputManager input, params Keys[] fallback)
        {
            foreach (List<Keys> stroke in GetHotkeyStrokes(name, source, fallback))
            {
                bool held = true;
                bool fresh = false;
                foreach (Keys key in stroke)
                {
                    if (!input.KeyDown(key))
                    {
                        held = false;
                        break;
                    }

                    if (input.IsKeyFresh(key))
                        fresh = true;
                }

                if (held && fresh)
                    return true;
            }

            return false;
        }

        public void CaptureHotkey(string name, string source, InputManager input, params Keys[] fallback)
        {
            foreach (List<Keys> stroke in GetHotkeyStrokes(name, source, fallback))
            {
                bool held = true;
                foreach (Keys key in stroke)
                {
                    if (!input.KeyDown(key))
                    {
                        held = false;
                        break;
                    }
                }

                if (!held)
                    continue;

                foreach (Keys key in stroke)
                    input.CaptureInput(key);
            }
        }

        // sometimes it's more convenient for the UI itself to check the hotkey
        // the consume methods let individual components decide what happens instead of
        // needing to work our way down from the hotkey lambda...
        // but then the responsibility is on the components to not eat hotkey input
        // unless they're actually focused/visible
        public bool ConsumeHotkeyOrDefault(string name, string source, InputManager input, params Keys[] fallback)
        {
            return ConsumeHotkeyCore(name, source, input, fallback);
        }

        public bool ConsumeHotkey(string name, string source, InputManager input)
        {
            return ConsumeHotkeyCore(name, source, input, null);
        }

        private bool ConsumeHotkeyCore(string name, string source, InputManager input, Keys[] fallback)
        {
            HotkeySave hotkey = FindInProfile(name, source);
            if (hotkey != null && hotkey.Stroke != null)
            {
                bool bound = false;
                for (int i = 0; i < hotkey.Stroke.Count; i++)
                {
                    if (string.IsNullOrWhiteSpace(hotkey.Stroke[i]))
                        continue;

                    bound = true;
                    if (TryConsumeStroke(hotkey.Stroke[i], input))
                        return true;
                }

                if (bound)
                    return false;
            }

            bool handled = false;
            if (fallback != null)
            {
                for (int i = 0; i < fallback.Length; i++)
                {
                    if (input.IsKeyFresh(fallback[i]))
                    {
                        input.CaptureInput(fallback[i]);
                        handled = true;
                    }
                }
            }

            return handled;
        }

        private bool TryConsumeStroke(string stroke, InputManager input)
        {
            if (string.IsNullOrWhiteSpace(stroke))
                return false;

            List<Keys> keys = ScratchStrokes.Count > 0
                ? ScratchStrokes.Pop()
                : new List<Keys>(8);

            keys.Clear();

            try
            {
                if (!TryReadStroke(stroke, keys) || keys.Count == 0)
                    return false;

                for (int i = 0; i < keys.Count; i++)
                {
                    if (!input.KeyDown(keys[i]))
                        return false;
                }

                if (!input.IsKeyFresh(keys[keys.Count - 1]))
                    return false;

                for (int i = 0; i < keys.Count; i++)
                    input.CaptureInput(keys[i]);

                return true;
            }
            finally
            {
                keys.Clear();
                if (ScratchStrokes.Count < MaxScratchStrokes)
                    ScratchStrokes.Push(keys);
            }
        }

        private static bool TryReadStroke(string stroke, List<Keys> keys)
        {
            ReadOnlySpan<char> remaining = stroke.AsSpan();

            while (!remaining.IsEmpty)
            {
                int dash = remaining.IndexOf('-');
                ReadOnlySpan<char> part = dash < 0 ? remaining : remaining.Slice(0, dash);
                part = part.Trim();

                if (!part.IsEmpty)
                {
                    if (!Enum.TryParse(part, out Keys key))
                        return false;

                    keys.Add(key);
                }

                if (dash < 0)
                    break;

                remaining = remaining.Slice(dash + 1);
            }

            return true;
        }

        private List<Keys> SortKeys(List<Keys> ks)
        {
            return ks.OrderByDescending(x => x).ToList();
        }

        public void Update(float elapsedms, InputManager input)
        {
            ActiveStrokeCount = 0;

            // pull out the awaiting keys
            while (ActiveStroke.Length < input.State.FreshKeysCount + input.InputUncapturedCount)
            {
                ActiveStroke = new Keys[ActiveStroke.Length * 2];
                ActiveStrokeSorted = new Keys[ActiveStroke.Length * 2];
            }

            Keys k;
            for (int i = 0; i < input.State.FreshKeysCount; i++)
            {
                k = input.State.FreshKeys[i];
                if (input.IsKeyFresh(k))
                {
                    ActiveStroke[ActiveStrokeCount] = k;
                    ActiveStrokeCount++;
                }
            }

            bool found = false;
            for (int i = 0; i < input.InputUncapturedCount; i++)
            {
                k = input.InputUncaptured[i];
                found = false;
                for (int o = 0; o < ActiveStrokeCount; o++)
                {
                    if (ActiveStroke[o] == k)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    ActiveStroke[ActiveStrokeCount] = k;
                    ActiveStrokeCount++;
                }
            }

            // if at this point we have no strokes, there's no need to proceed
            if (ActiveStrokeCount == 0)
                return;

            // now sort the stroke
            // sort by descending
            ActiveStrokeSorted[0] = ActiveStroke[0];
            for (int i = 1; i < ActiveStrokeCount; i++)
            {
                // find the appropriate place to put this key
                k = ActiveStroke[i];
                found = false;
                for (int o = 0; o < i; o++)
                {
                    if (k > ActiveStrokeSorted[o])
                    {
                        found = true;
                        for (int p = i; p > o; p--)
                        {
                            ActiveStrokeSorted[p] = ActiveStrokeSorted[p - 1];
                        }
                        ActiveStrokeSorted[o] = k;
                        break;
                    }
                }
                if (!found)
                    ActiveStrokeSorted[i] = k;
            }

            // exact strokes (including combos) take priority
            List<HotkeyResult> results = SearchStrokeTree(ActiveStrokeSorted, ActiveStrokeCount);
            if (TryProcessResults(results, ActiveStrokeSorted, ActiveStrokeCount, elapsedms, input))
                return;

            // if several keys are held/pressed at once and there is no exact combo,
            // still allow each fresh single-key hotkey to fire
            if (ActiveStrokeCount < 2)
                return;

            // unless it's a modifier
            for (int i = 0; i < ActiveStrokeCount; i++)
            {
                if (IsModifierKey(ActiveStroke[i]))
                    return;
            }

            for (int i = 0; i < ActiveStrokeCount; i++)
            {
                Keys key = ActiveStroke[i];
                if (!input.IsKeyFresh(key))
                    continue;

                SingleKeyStroke[0] = key;
                List<HotkeyResult> singleResults = SearchStrokeTree(SingleKeyStroke, 1);
                TryProcessResults(singleResults, SingleKeyStroke, 1, elapsedms, input);
            }
        }

        private bool TryProcessResults(List<HotkeyResult>? results, Keys[] keys, int keyCount,
            float elapsedms, InputManager input)
        {
            if (results == null)
                return false;

            foreach (HotkeyResult h in results)
            {
                if (HotkeyFunctions.TryGetValue(h.Source, out Dictionary<string, Func<float, InputManager, Keys[], int, bool>> dict)
                    && dict.TryGetValue(h.Name, out Func<float, InputManager, Keys[], int, bool> func)
                    && func(elapsedms, input, keys, keyCount))
                {
                    for (int i = 0; i < keyCount; i++)
                        input.CaptureInput(keys[i]);
                    return true;
                }
            }

            return false;
        }

        private static bool IsModifierKey(Keys key)
        {
            return key == Keys.LeftShift || key == Keys.RightShift
                || key == Keys.LeftControl || key == Keys.RightControl
                || key == Keys.LeftAlt || key == Keys.RightAlt
                || key == Keys.LeftWindows || key == Keys.RightWindows;
        }

        public void Save(string path)
        {
            try
            {
                FileUtility.WriteToFile(path, JsonConvert.SerializeObject(Profile, Formatting.Indented));
            }
            catch (Exception e)
            {
                if (ErrorLogCallback != null)
                    ErrorLogCallback("Failed to save hotkey profile: " + e.Message);
                return;
            }
            //ConsoleManager.Log(eLogType.LOG, "HotkeyManager", "Saved profile at '" + Path.GetFullPath(path) + "'.", null);
        }

        public List<HotkeySave> Load(string path)
        {
            List<HotkeySave> loaded;
            try
            {
                loaded = JsonConvert.DeserializeObject<List<HotkeySave>>(FileUtility.ReadFromFile(path));
            }
            catch (Exception e)
            {
                if (ErrorLogCallback != null)
                    ErrorLogCallback("Failed to load profile: " + e.Message);
                return null;
            }

            if (loaded == null)
            {
                if (ErrorLogCallback != null)
                    ErrorLogCallback("Failed to load profile: File empty or not found.");
                return null;
            }

            return loaded;
        }

        public void LoadProfile(List<HotkeySave> prof)
        {
            for (int i = 0; i < Profile.Count; i++)
            {
                Profile[i].Stroke.Clear();
            }

            for (int i = 0; i < prof.Count; i++)
            {
                // does it exist in the current settings?
                bool found = false;
                for (int o = 0; o < Profile.Count; o++)
                {
                    if (prof[i].Name == Profile[o].Name && prof[i].Source == Profile[o].Source)
                    {
                        found = true;
                        Profile[o].Stroke.AddRange(prof[i].Stroke);
                        break;
                    }
                }

                if (found)
                    continue;

                List<string> stroke = new List<string>();
                Profile.Add(new HotkeySave(prof[i].Name, prof[i].Source, stroke));
                stroke.AddRange(prof[i].Stroke);
            }

            // update Strokes

            // first clear the existing tree out
            foreach (HotkeyTreeNode node in StrokeTree.Values)
                node.Destroy();
            StrokeTree.Clear();

            // reregister every registered method
            foreach (KeyValuePair<string, Dictionary<string, 
                Func<float, InputManager, Keys[], int, bool>>>
                sourceKVP in HotkeyFunctions)
            {
                foreach (KeyValuePair<string,
                    Func<float, InputManager, Keys[], int, bool>> nameKVP in sourceKVP.Value)
                {
                    Register(sourceKVP.Key, nameKVP.Key, nameKVP.Value);
                }
            }
        }

        public void ReapplyProfile()
        {
            foreach (HotkeyTreeNode node in StrokeTree.Values)
                node.Destroy();
            StrokeTree.Clear();

            foreach (KeyValuePair<string, Dictionary<string, Func<float, InputManager, Keys[], int, bool>>> source in HotkeyFunctions)
            {
                foreach (KeyValuePair<string, Func<float, InputManager, Keys[], int, bool>> name in source.Value)
                {
                    Register(name.Key, source.Key, name.Value);
                }
            }
        }

        public List<HotkeySave> MergeHotkeySaves(List<HotkeySave> lista, List<HotkeySave> listb)
        {
            // note: listb takes priority
            List<HotkeySave> results = new List<HotkeySave>();
            
            for (int i = 0; i < lista.Count; i++)
            {
                HotkeySave hs = lista[i];
                List<string> stroke = new List<string>();
                stroke.AddRange(hs.Stroke);
                results.Add(new HotkeySave(hs.Name, hs.Source, stroke));
            }

            for (int i = 0; i < listb.Count; i++)
            {
                HotkeySave hs = listb[i];
                bool found = false;
                for (int o = 0; o < results.Count; o++)
                {
                    if (results[o].Source == hs.Source
                        && results[o].Name == hs.Name)
                    {
                        results[o].Stroke.Clear();
                        results[o].Stroke.AddRange(hs.Stroke);
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    List<string> stroke = new List<string>();
                    stroke.AddRange(hs.Stroke);
                    results.Add(new HotkeySave(hs.Name, hs.Source, stroke));
                }
            }

            return results;
        }

        public List<HotkeyResult> SearchStrokeTree(Keys[] keys, int count)
        {
            int depth = 0;
            Dictionary<Keys, HotkeyTreeNode> next = StrokeTree;
            while (next != null)
            {
                if (next.TryGetValue(keys[depth], out HotkeyTreeNode node))
                {
                    // found the next one
                    depth++;
                    if (depth == count)
                        return node.Result;

                    next = node.Nodes;
                }
                else
                {
                    next = null;
                }
            }
            return null;
        }

        public void AddStroke(Keys[] keys, int count, HotkeyResult result)
        {
            int depth = 0;
            Dictionary<Keys, HotkeyTreeNode> next = StrokeTree;
            while (depth < count)
            {
                if (!next.TryGetValue(keys[depth], out HotkeyTreeNode node))
                {
                    node = new HotkeyTreeNode();
                    next.Add(keys[depth], node);
                }

                depth++;
                if (depth == count)
                {
                    node.Result.Add(result);
                    return;
                }

                next = node.Nodes;
            }
        }
    }
}