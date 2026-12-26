using System.Collections.Generic;
using InfiniteRoad.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Sound settings (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    // two switches, "MUSIC ON/OFF" and "SOUND ON/OFF", on the start screen (top left, one under the other,
    // so they never reach the SHOP button on narrow phones) and on the pause screen (side by side).
    //  - MUSIC: the background music
    //  - SOUND: every sound effect (jumps, coins, crashes, buttons) and the vehicles' engines and horns
    // The choice is saved on the phone by GameAudio.
    public partial class GameUI
    {
        // Size of one switch button (UI pixels) and the gap between the two
        private const float SoundButtonWidth = 250f;
        private const float SoundButtonHeight = 100f;
        private const float SoundButtonGap = 20f;

        // One switch on screen: its background, its label, and whether it is the music or the sound switch
        private struct SoundSwitch
        {
            public Image background;
            public Text label;
            public bool isMusic;
        }

        // Every switch built (start screen + pause screen), refreshed together
        private readonly List<SoundSwitch> soundSwitches = new List<SoundSwitch>();

        // Builds the MUSIC and SOUND switches, side by side or one under the other.
        // anchor: the point of the parent they hang from; firstMin: the bottom-left corner of the first switch from that point.
        private void BuildSoundSwitches(RectTransform parent, Vector2 anchor, Vector2 firstMin, bool stacked)
        {
            for (int i = 0; i < 2; i++)
            {
                bool isMusic = i == 0;
                Vector2 step = stacked
                    ? new Vector2(0f, -(SoundButtonHeight + SoundButtonGap))   // the second one below the first
                    : new Vector2(SoundButtonWidth + SoundButtonGap, 0f);      // the second one to the right
                Vector2 min = firstMin + step * i;

                Button button = CreateButton(isMusic ? "MusicSwitch" : "SoundSwitch", parent, "", Primary, 34);
                SetAnchors((RectTransform)button.transform, anchor, anchor, min, min + new Vector2(SoundButtonWidth, SoundButtonHeight));
                button.onClick.AddListener(() => ToggleSound(isMusic));

                // Keep our own colours exactly (the button would otherwise tint them)
                ColorBlock colors = button.colors;
                colors.normalColor = Color.white;
                colors.selectedColor = Color.white;
                button.colors = colors;

                soundSwitches.Add(new SoundSwitch
                {
                    background = button.GetComponent<Image>(),
                    label = button.GetComponentInChildren<Text>(),
                    isMusic = isMusic
                });
            }
            RefreshSoundSwitches();
        }

        // A switch was tapped: flip that setting
        private static void ToggleSound(bool isMusic)
        {
            if (isMusic) GameAudio.SetMusicOn(!GameAudio.MusicOn);
            else GameAudio.SetSoundOn(!GameAudio.SoundOn);
        }

        // Shows "ON" in blue or "OFF" in grey on every switch
        private void RefreshSoundSwitches()
        {
            foreach (SoundSwitch item in soundSwitches)
            {
                if (item.background == null) continue; // destroyed with the scene
                bool on = item.isMusic ? GameAudio.MusicOn : GameAudio.SoundOn;
                item.label.text = (item.isMusic ? "MUSIC " : "SOUND ") + (on ? "ON" : "OFF");
                item.background.color = on ? Primary : CardMuted;
            }
        }

        // Starts / stops listening for setting changes
        private void SubscribeSound() { GameAudio.SettingsChanged += RefreshSoundSwitches; }
        private void UnsubscribeSound() { GameAudio.SettingsChanged -= RefreshSoundSwitches; }
    }
}
