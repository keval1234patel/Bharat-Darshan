using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace InfiniteRoad.Input
{
    // The four moves a player can make
    public enum RunnerCommand
    {
        Left,   // move one lane to the left
        Right,  // move one lane to the right
        Jump,   // jump over low obstacles
        Slide   // slide under high obstacles
    }

    // PlayerInputReader turns raw input into simple game commands.
    // It supports:
    //  - Keyboard: arrows or A/D (lanes), W/Up/Space (jump), S/Down (slide), Esc/P (pause)
    //  - Touch screens: swipe left/right/up/down, tap
    //  - Mouse: click-and-drag works like a swipe (handy for testing in the editor)
    // Other scripts listen to its events and never read the keyboard or the screen directly.
    public class PlayerInputReader : MonoBehaviour
    {
        // How far a finger must move (in inches on the screen) before it counts as a swipe.
        // Using inches (not pixels) makes swipes feel the same on small and large screens.
        [SerializeField] private float swipeDistanceInches = 0.22f;

        // Screen DPI to use when the device does not report one
        private const float FallbackDpi = 160f;

        // Fired when the player asks for a move (left, right, jump, slide)
        public event Action<RunnerCommand> CommandIssued;

        // Fired on a tap or a "confirm" key (used to start the game)
        public event Action Confirmed;

        // True when the last Confirmed came from the keyboard (Space / Enter), false when it was a tap on the screen.
        // The start screen only starts a run from the keyboard or its TAP TO RUN button, not from a tap anywhere.
        public bool ConfirmFromKeyboard { get; private set; }

        // Fired when the pause key is pressed
        public event Action PauseRequested;

        // Asked before an upward swipe becomes a jump, with the screen point where the swipe started.
        // The UI uses it to close a notification card that was swiped up; returning true means
        // "the swipe was used to close a card", so the runner does not jump.
        public static Func<Vector2, bool> SwipeUpCatcher;

        // Where the current press/touch started on the screen
        private Vector2 pressStartPosition;

        // True while a finger or mouse button is held down
        private bool isPressing;

        // True once the current press has already produced a swipe (one swipe per touch)
        private bool swipeUsed;

        // True when the current press started on a UI button (so it should not also start a swipe)
        private bool pressStartedOnUI;

        // Update runs once per frame and checks every kind of input
        private void Update()
        {
            ReadKeyboard();
            ReadPointer();
        }

        // ---------- Keyboard ----------

        // Checks the keys used to control the runner
        private void ReadKeyboard()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return; // no keyboard attached (e.g. a phone)

            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) Issue(RunnerCommand.Left);
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) Issue(RunnerCommand.Right);
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Issue(RunnerCommand.Jump);
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Issue(RunnerCommand.Slide);
            if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame) ConfirmByKeyboard();
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame) PauseRequested?.Invoke();
#else
            // Old input system fallback
            if (UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow) || UnityEngine.Input.GetKeyDown(KeyCode.A)) Issue(RunnerCommand.Left);
            if (UnityEngine.Input.GetKeyDown(KeyCode.RightArrow) || UnityEngine.Input.GetKeyDown(KeyCode.D)) Issue(RunnerCommand.Right);
            if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow) || UnityEngine.Input.GetKeyDown(KeyCode.W) || UnityEngine.Input.GetKeyDown(KeyCode.Space)) Issue(RunnerCommand.Jump);
            if (UnityEngine.Input.GetKeyDown(KeyCode.DownArrow) || UnityEngine.Input.GetKeyDown(KeyCode.S)) Issue(RunnerCommand.Slide);
            if (UnityEngine.Input.GetKeyDown(KeyCode.Space) || UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.R)) ConfirmByKeyboard();
            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape) || UnityEngine.Input.GetKeyDown(KeyCode.P)) PauseRequested?.Invoke();
#endif
        }

        // ---------- Touch and mouse ----------

        // Reads the finger or mouse: start of press, dragging (swipe), and release (tap)
        private void ReadPointer()
        {
            bool pressedThisFrame;
            bool releasedThisFrame;
            bool isHeld;
            Vector2 position;

#if ENABLE_INPUT_SYSTEM
            // "Pointer" covers both mouse and touch screen with the same code
            Pointer pointer = Pointer.current;
            if (pointer == null) return;
            pressedThisFrame = pointer.press.wasPressedThisFrame;
            releasedThisFrame = pointer.press.wasReleasedThisFrame;
            isHeld = pointer.press.isPressed;
            position = pointer.position.ReadValue();
#else
            // In the old input system, touches are also reported as mouse button 0
            pressedThisFrame = UnityEngine.Input.GetMouseButtonDown(0);
            releasedThisFrame = UnityEngine.Input.GetMouseButtonUp(0);
            isHeld = UnityEngine.Input.GetMouseButton(0);
            position = UnityEngine.Input.mousePosition;
#endif

            // A new press starts: remember where
            if (pressedThisFrame)
            {
                isPressing = true;
                swipeUsed = false;
                pressStartPosition = position;
                pressStartedOnUI = IsPointerOverUI();
            }

            // While held, check if the finger has moved far enough to be a swipe
            if (isPressing && isHeld && !swipeUsed && !pressStartedOnUI)
            {
                Vector2 delta = position - pressStartPosition;
                if (delta.magnitude >= SwipeDistancePixels())
                {
                    swipeUsed = true; // only one swipe per touch
                    RunnerCommand command = DirectionToCommand(delta);
                    bool closedCard = command == RunnerCommand.Jump && SwipeUpCatcher != null && SwipeUpCatcher(pressStartPosition);
                    if (!closedCard) Issue(command);
                }
            }

            // The press ends: if it never turned into a swipe, it was a tap
            if (releasedThisFrame && isPressing)
            {
                isPressing = false;
                if (!swipeUsed && !pressStartedOnUI)
                {
                    ConfirmFromKeyboard = false;
                    Confirmed?.Invoke();
                }
            }
        }

        // A confirm key was pressed (Space, Enter or R)
        private void ConfirmByKeyboard()
        {
            ConfirmFromKeyboard = true;
            Confirmed?.Invoke();
        }

        // Converts the swipe distance from inches to pixels for this screen
        private float SwipeDistancePixels()
        {
            float dpi = Screen.dpi > 1f ? Screen.dpi : FallbackDpi;
            return swipeDistanceInches * dpi;
        }

        // Turns a swipe direction into a command: whichever direction (sideways or up/down) is stronger wins
        private static RunnerCommand DirectionToCommand(Vector2 delta)
        {
            if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
            {
                return delta.x > 0f ? RunnerCommand.Right : RunnerCommand.Left;
            }
            return delta.y > 0f ? RunnerCommand.Jump : RunnerCommand.Slide;
        }

        // True when the pointer is over a UI element such as a button
        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        // Sends a movement command to every listener
        private void Issue(RunnerCommand command)
        {
            CommandIssued?.Invoke(command);
        }
    }
}
