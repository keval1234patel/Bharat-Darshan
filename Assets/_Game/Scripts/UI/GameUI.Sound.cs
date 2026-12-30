using System.Collections.Generic;
using InfiniteRoad.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Sound settings (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    // two switches, "SOUND ON/OFF" and "VOICE ON/OFF", on the start screen (top left, one under the other,
    // so they never reach the SHOP button on narrow phones) and on the pause screen (side by side).
    //  - SOUND: everything you hear except the voice: the music, coins, jumps, crashes, buttons, engines and horns,
    //           and the animals' calls and the river's water
    //  - VOICE: the phone talking about the places (reading the facts on the cards out loud)
    // The choice is saved on the phone by GameAudio.
    public partial class GameUI
    {
        // Size of one switch button (UI pixels) and the gap between two
        private const float SoundButtonWidth = 250f;
        private const float SoundButtonHeight = 100f;
        private const float SoundButtonGap = 20f;

        // Which setting a switch changes
        private enum SoundSetting { Sound, Voice }

        // How many switches there are in a row or column (one per setting)
        private const int SoundSwitchCount = 2;

        // One switch on screen: its background, its label, and which setting it changes
        private struct SoundSwitch
        {
            public Image background;
            public Text label;
            public SoundSetting setting;
        }

        // Every switch built (start screen + pause screen), refreshed together
        private readonly List<SoundSwitch> soundSwitches = new List<SoundSwitch>();

        // The width of the switches side by side (for centring them)
        private static float SoundSwitchesRowWidth => SoundButtonWidth * SoundSwitchCount + SoundButtonGap * (SoundSwitchCount - 1);

        // Builds the SOUND and VOICE switches, side by side or one under the other.
        // anchor: the point of the parent they hang from; firstMin: the bottom-left corner of the first switch from that point.
        private void BuildSoundSwitches(RectTransform parent, Vector2 anchor, Vector2 firstMin, bool stacked)
        {
            for (int i = 0; i < SoundSwitchCount; i++)
            {
                SoundSetting setting = (SoundSetting)i;
                Vector2 step = stacked
                    ? new Vector2(0f, -(SoundButtonHeight + SoundButtonGap))   // each one below the one before
                    : new Vector2(SoundButtonWidth + SoundButtonGap, 0f);      // each one to the right of the one before
                Vector2 min = firstMin + step * i;

                Button button = CreateButton(setting + "Switch", parent, "", Primary, 34);
                SetAnchors((RectTransform)button.transform, anchor, anchor, min, min + new Vector2(SoundButtonWidth, SoundButtonHeight));
                button.onClick.AddListener(() => ToggleSound(setting));

                // Keep our own colours exactly (the button would otherwise tint them)
                ColorBlock colors = button.colors;
                colors.normalColor = Color.white;
                colors.selectedColor = Color.white;
                button.colors = colors;

                soundSwitches.Add(new SoundSwitch
                {
                    background = button.GetComponent<Image>(),
                    label = button.GetComponentInChildren<Text>(),
                    setting = setting
                });
            }
            RefreshSoundSwitches();
        }

        // A switch was tapped: flip that setting
        private static void ToggleSound(SoundSetting setting)
        {
            switch (setting)
            {
                case SoundSetting.Sound:
                    // Music and sound effects go on or off together
                    bool turnOn = !IsSoundSettingOn(SoundSetting.Sound);
                    GameAudio.SetMusicOn(turnOn);
                    GameAudio.SetSoundOn(turnOn);
                    break;
                default: GameAudio.SetVoiceOn(!GameAudio.VoiceOn); break;
            }
        }

        // Whether a setting is on now
        private static bool IsSoundSettingOn(SoundSetting setting)
        {
            switch (setting)
            {
                // On if anything is still playing (a player of an older version may have turned off only one of them)
                case SoundSetting.Sound: return GameAudio.MusicOn || GameAudio.SoundOn;
                default: return GameAudio.VoiceOn;
            }
        }

        // Shows "ON" in blue or "OFF" in grey on every switch
        private void RefreshSoundSwitches()
        {
            foreach (SoundSwitch item in soundSwitches)
            {
                if (item.background == null) continue; // destroyed with the scene
                bool on = IsSoundSettingOn(item.setting);
                item.label.text = item.setting.ToString().ToUpperInvariant() + (on ? " ON" : " OFF");
                item.background.color = on ? Primary : CardMuted;
            }
        }

        // Starts / stops listening for setting changes
        private void SubscribeSound() { GameAudio.SettingsChanged += RefreshSoundSwitches; }
        private void UnsubscribeSound() { GameAudio.SettingsChanged -= RefreshSoundSwitches; }
    }
}
