#if UNITY_IOS
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FlowBlast.Editor
{
    /// <summary>
    /// CocoaPods ile gelen Google kutuphaneleri (Mobile Ads, UMP) Pods projesinde iOS 12.0 hedefiyle olusuyor.
    /// Yeni Xcode surumleri bu kadar eski hedefi desteklemedigi icin derleme hata veriyor.
    /// Pod kurulumundan (External Dependency Manager) sonra Pods projesindeki tum hedefler
    /// uygulamanin kendi minimum iOS surumune (Player Settings) yukseltilir.
    /// </summary>
    public sealed class PodsDeploymentTargetFix : IPostprocessBuildWithReport
    {
        // EDM'in pod install adimindan ve diger duzeltmelerden sonra
        public int callbackOrder => 1001;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            string podsProject = Path.Combine(report.summary.outputPath, "Pods", "Pods.xcodeproj", "project.pbxproj");
            if (!File.Exists(podsProject))
            {
                Debug.LogWarning("[FlowBlast] PodsDeploymentTargetFix: Pods projesi bulunamadi (pod install calismamis olabilir).");
                return;
            }

            string target = PlayerSettings.iOS.targetOSVersionString;
            if (!float.TryParse(target, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float minVersion))
                minVersion = 15f;

            string text = File.ReadAllText(podsProject);
            int changed = 0;

            string updated = Regex.Replace(text, @"IPHONEOS_DEPLOYMENT_TARGET = ([0-9.]+);", m =>
            {
                if (float.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float current)
                    && current >= minVersion)
                    return m.Value;

                changed++;
                return "IPHONEOS_DEPLOYMENT_TARGET = " + target + ";";
            });

            if (changed == 0)
                return;

            File.WriteAllText(podsProject, updated);
            Debug.Log("[FlowBlast] PodsDeploymentTargetFix: " + changed + " Pods ayari iOS " + target + " hedefine yukseltildi.");
        }
    }
}
#endif
