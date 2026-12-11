#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PaiSho.EditorTools
{
    /// <summary>
    /// Pins Apple export-compliance honesty on every iOS player build.
    ///
    /// Unity 6 has no <c>PlayerSettings</c> / <c>ProjectSettings.asset</c> key for
    /// <c>ITSAppUsesNonExemptEncryption</c> — App Store Connect reads the generated
    /// Xcode <c>Info.plist</c>. This post-step sets that Boolean to false so TestFlight
    /// uploads are not blocked by the compliance questionnaire every build.
    ///
    /// Only honest while the product uses exempt OS/Unity networking (HTTPS /
    /// <c>UnityWebRequest</c> / NSURLSession) and no custom crypto libraries.
    /// Revisit if custom encryption is added.
    /// </summary>
    public sealed class IosExportComplianceBuildStep : IPostprocessBuildWithReport
    {
        public const string PlistKey = "ITSAppUsesNonExemptEncryption";

        private static readonly Regex ExistingKeyRegex = new Regex(
            @"<key>\s*ITSAppUsesNonExemptEncryption\s*</key>\s*<false\s*/>|<key>\s*ITSAppUsesNonExemptEncryption\s*</key>\s*<true\s*/>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            string plistPath = Path.Combine(report.summary.outputPath, "Info.plist");
            if (!File.Exists(plistPath))
            {
                Debug.LogError($"[iOS] Export compliance: missing Info.plist at {plistPath}");
                return;
            }

            string contents = File.ReadAllText(plistPath);
            string entry = $"\t<key>{PlistKey}</key>\n\t<false/>\n";

            if (ExistingKeyRegex.IsMatch(contents))
            {
                contents = ExistingKeyRegex.Replace(contents, $"<key>{PlistKey}</key>\n\t<false/>", 1);
            }
            else
            {
                int dictClose = contents.LastIndexOf("</dict>", StringComparison.OrdinalIgnoreCase);
                if (dictClose < 0)
                {
                    Debug.LogError($"[iOS] Export compliance: could not find root </dict> in {plistPath}");
                    return;
                }

                contents = contents.Insert(dictClose, entry);
            }

            File.WriteAllText(plistPath, contents);
            Debug.Log(
                $"[iOS] Export compliance: set {PlistKey}=false in Info.plist " +
                "(standard HTTPS / OS crypto only; revisit if custom encryption is added).");
        }
    }
}
#endif
