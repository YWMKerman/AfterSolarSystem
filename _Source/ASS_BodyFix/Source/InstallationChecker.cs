using System;
using System.IO;
using UnityEngine;
using KSP.Localization;

namespace AfterSolarSystem
{
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    class ASSInstallationCheck : MonoBehaviour
    {
        public void Start()
        {
            try
            {
                CheckPrincipia();
            }
            catch (Exception ex)
            {
                Debug.Log("[AfterSolarSystem] ASSInstallationCheck.Start() caught an exception: " + ex);
            }
            finally
            {
                Destroy(this);
            }
        }

        internal static string PrincipiaConflictPath(string root)
        {
            return Path.Combine(root, "GameData", "Principia", "real_solar_system",
                "initial_state_jd_2433282_500000000.cfg");
        }

        private static void CheckPrincipia()
        {
            string principiaFilePath = PrincipiaConflictPath(KSPUtil.ApplicationRootPath);
            if (File.Exists(principiaFilePath))
            {
                Debug.Log("[AfterSolarSystem] Conflicting Principia file detected!");

                string warningMessage = Localizer.Format("#InstallationChecker_PrincipiaConflict");
                string title = Localizer.Format("#InstallationChecker_Title");
                string openAndExitButtonText = Localizer.Format("#InstallationChecker_OpenAndExit");
                string closeButtonText = Localizer.Format("#InstallationChecker_Close");

                PopupDialog.SpawnPopupDialog
                (
                    new Vector2(0.0f, 0.0f),
                    new Vector2(0.0f, 0.0f),
                    new MultiOptionDialog
                    (
                        "ASS_PrincipiaCheck",
                        warningMessage,
                        title,
                        HighLogic.UISkin,
                        new Rect(0.25f, 0.75f, 500f, 140f),
                        new DialogGUIFlexibleSpace(),
                        new DialogGUIButton
                        (
                            openAndExitButtonText,
                            delegate
                            {
                                OpenPrincipiaFolder(principiaFilePath);
                                QuitGame();
                            },
                            180.0f,
                            30.0f,
                            true
                        ),
                        new DialogGUIButton
                        (
                            closeButtonText,
                            delegate
                            {
                                Debug.Log("[AfterSolarSystem] User closed the Principia warning dialog.");
                            },
                            180.0f,
                            30.0f,
                            true
                        )
                    ),
                    false,
                    HighLogic.UISkin,
                    true,
                    string.Empty
                );
            }
        }

        private static void OpenPrincipiaFolder(string filePath)
        {
            try
            {
                string folderPath = Path.GetDirectoryName(filePath);
                if (Directory.Exists(folderPath))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = folderPath,
                        UseShellExecute = true,
                        Verb = "open"
                    });
                }
                else
                {
                    Debug.LogWarning("[AfterSolarSystem] The specified folder does not exist: " + folderPath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[AfterSolarSystem] Failed to open folder: " + ex);
            }
        }

        private static void QuitGame()
        {
            Debug.Log("[AfterSolarSystem] Quitting the game due to critical installation issues.");
            Application.Quit();
        }
    }
}
