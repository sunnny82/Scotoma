using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scotoma.Core;

namespace Scotoma.Tests.EditMode
{
    public sealed class ScotomaWaveP1_2EditModeTests
    {
        [Test]
        public void G3_06_AccessibilitySettings_Persist_ColorblindPalettesDiffer_AndResetCleanly()
        {
            ScotomaUserSettings.ResetToDefaults();
            Assert.IsFalse(ScotomaUserSettings.ReduceMotionSickness);
            Assert.AreEqual(ScotomaColorblindMode.Off, ScotomaUserSettings.ColorblindMode);
            Assert.IsFalse(ScotomaUserSettings.ClosedCaptionsEnabled);
            Assert.IsTrue(ScotomaUserSettings.ShowContextPrompts);
            Assert.IsTrue(ScotomaUserSettings.OnboardingHintsEnabled);

            ScotomaUserSettings.ReduceMotionSickness = true;
            ScotomaUserSettings.ClosedCaptionsEnabled = true;
            ScotomaUserSettings.ShowContextPrompts = false;
            ScotomaUserSettings.OnboardingHintsEnabled = false;
            Assert.IsTrue(ScotomaUserSettings.ReduceMotionSickness);
            Assert.IsTrue(ScotomaUserSettings.ClosedCaptionsEnabled);
            Assert.IsFalse(ScotomaUserSettings.ShowContextPrompts);
            Assert.IsFalse(ScotomaUserSettings.OnboardingHintsEnabled);

            ScotomaUserSettings.ColorblindMode = ScotomaColorblindMode.Off;
            ScotomaUserSettings.GetAccessibleSemanticColors(out Color offAvail, out _, out Color offDanger);
            ScotomaUserSettings.ColorblindMode = ScotomaColorblindMode.DeuteranopiaProtanopia;
            ScotomaUserSettings.GetAccessibleSemanticColors(out Color deutAvail, out _, out Color deutDanger);
            ScotomaUserSettings.ColorblindMode = ScotomaColorblindMode.Tritanopia;
            ScotomaUserSettings.GetAccessibleSemanticColors(out Color tritAvail, out _, out Color tritDanger);
            ScotomaUserSettings.ColorblindMode = ScotomaColorblindMode.HighContrast;
            ScotomaUserSettings.GetAccessibleSemanticColors(out Color hcAvail, out _, out Color hcDanger);

            Assert.AreNotEqual(offAvail, deutAvail, "Deuteranopia available color must differ from default");
            Assert.AreNotEqual(offDanger, deutDanger, "Deuteranopia danger color must differ from default");
            Assert.AreNotEqual(deutAvail, tritAvail, "Tritanopia available color must differ from Deuteranopia");
            Assert.AreNotEqual(offAvail, hcAvail, "HighContrast available color must differ from default");
            Assert.AreNotEqual(offDanger, hcDanger, "HighContrast danger color must differ from default");

            ScotomaUserSettings.ResetToDefaults();
            Assert.IsFalse(ScotomaUserSettings.ReduceMotionSickness);
            Assert.AreEqual(ScotomaColorblindMode.Off, ScotomaUserSettings.ColorblindMode);
            Assert.IsFalse(ScotomaUserSettings.ClosedCaptionsEnabled);
            Assert.IsTrue(ScotomaUserSettings.ShowContextPrompts);
            Assert.IsTrue(ScotomaUserSettings.OnboardingHintsEnabled);
        }

        [Test]
        public void G3_08_MainScene_MainNavigation_UsesSerializedVerticalLayoutGroup_AndExpandScaler()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity", OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "Main.unity must open cleanly");

            GameObject navObj = GameObject.Find("MainNavigation");
            Assert.IsNotNull(navObj, "MainNavigation must exist in Main.unity");
            VerticalLayoutGroup vlg = navObj.GetComponent<VerticalLayoutGroup>();
            Assert.IsNotNull(vlg, "MainNavigation must have serialized VerticalLayoutGroup");
            ContentSizeFitter csf = navObj.GetComponent<ContentSizeFitter>();
            Assert.IsNotNull(csf, "MainNavigation must have serialized ContentSizeFitter");
            Assert.AreEqual(ContentSizeFitter.FitMode.PreferredSize, csf.verticalFit);

            Button[] buttons = navObj.GetComponentsInChildren<Button>(true);
            Assert.GreaterOrEqual(buttons.Length, 4, "MainNavigation must contain title buttons");
            foreach (Button btn in buttons)
            {
                LayoutElement le = btn.GetComponent<LayoutElement>();
                Assert.IsNotNull(le, $"Button {btn.name} must have LayoutElement");
                Assert.GreaterOrEqual(le.preferredHeight, 40.0f, $"Button {btn.name} preferredHeight must be >= 40");
            }

            CanvasScaler scaler = navObj.GetComponentInParent<CanvasScaler>();
            Assert.IsNotNull(scaler);
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode);
        }

        [Test]
        public void ClueConsolidation_And_InventoryInputAction_AreConfigured()
        {
            Assert.AreEqual(8, ClueDocumentBinder.TotalClueCount);
            ScotomaInput.EnsureInitialized();
            var invAction = ScotomaInput.GetRebindableAction(ScotomaRebindableAction.Inventory);
            Assert.IsNotNull(invAction, "Inventory InputAction must exist and be rebindable");
            Assert.AreEqual("Q", ScotomaInput.GetBindingDisplayName(ScotomaRebindableAction.Inventory));
        }
    }
}
