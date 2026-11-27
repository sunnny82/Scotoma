using NUnit.Framework;
using Scotoma.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Scotoma.Tests.PlayMode
{
    public sealed class UnityCompatibilityPlayModeTests
    {
        [Test]
        public void UnityCompatibility_DebugResetRemainsADeveloperOnlyKeyboardChord()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                // Frame-specific input queries use dynamic player updates, not editor updates.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                keyboard.MakeCurrent();
                Assert.IsFalse(keyboard.rKey.wasPressedThisFrame);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                InputSystem.Update();
                keyboard.MakeCurrent();
                Assert.IsFalse(ScotomaInput.DebugResetPressedThisFrame());

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl, Key.LeftShift, Key.R));
                InputSystem.Update();
                keyboard.MakeCurrent();
                Assert.IsTrue(keyboard.rKey.wasPressedThisFrame);
                Assert.AreEqual(Debug.isDebugBuild, ScotomaInput.DebugResetPressedThisFrame());
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }
    }
}
