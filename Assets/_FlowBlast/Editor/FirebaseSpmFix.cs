#if UNITY_IOS
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace FlowBlast.Editor
{
    /// <summary>
    /// iOS build sonrasi Firebase duzeltmeleri (Swift Package Manager ile kurulum icin):
    ///  1. External Dependency Manager, ayni depodan (firebase-ios-sdk) gelen birden fazla paketten
    ///     sadece ilkini Xcode projesine ekliyor. Eksik kalan Firebase paketleri UnityFramework hedefine eklenir.
    ///  2. CocoaPods'ta otomatik gelen Crashlytics "run" adimi SPM'de eklenmiyor. Bu adim olmadan dSYM
    ///     dosyalari yuklenmez ve cokme raporlari okunamaz. Ana hedefe derlemenin son adimi olarak eklenir.
    /// Diger tum build adimlarindan sonra calisir; zaten yapilmis olani tekrar yapmaz.
    /// </summary>
    public sealed class FirebaseSpmFix : IPostprocessBuildWithReport
    {
        private static readonly string[] Products = { "FirebaseCore", "FirebaseAnalytics", "FirebaseCrashlytics" };
        private const string CrashlyticsPhaseName = "Crashlytics: dSYM yukle";

        public int callbackOrder => 1000;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            string projPath = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            if (!File.Exists(projPath))
                return;

            string text = File.ReadAllText(projPath);
            var project = new PBXProject();
            project.ReadFromString(text);

            bool changed = AddMissingPackages(project, text);
            changed |= AddCrashlyticsRunScript(project, text);

            if (changed)
                File.WriteAllText(projPath, project.WriteToString());
        }

        private static bool AddMissingPackages(PBXProject project, string text)
        {
            Match package = Regex.Match(text,
                "([0-9A-F]{24}) /\\* XCRemoteSwiftPackageReference \"[^\"]*\" \\*/ = \\{[^}]*?repositoryURL = \"?https://github\\.com/firebase/firebase-ios-sdk",
                RegexOptions.Singleline);

            if (!package.Success)
            {
                Debug.LogWarning("[FlowBlast] FirebaseSpmFix: firebase-ios-sdk paket referansi bulunamadi; paket duzeltmesi atlandi.");
                return false;
            }

            string target = project.GetUnityFrameworkTargetGuid();
            int added = 0;
            foreach (string product in Products)
            {
                if (Regex.IsMatch(text, "productName = \"?" + product + "\"?;"))
                    continue;

                project.AddRemotePackageFrameworkToProject(target, product, package.Groups[1].Value, false);
                added++;
            }

            if (added > 0)
                Debug.Log("[FlowBlast] FirebaseSpmFix: " + added + " eksik Firebase paketi Xcode projesine eklendi.");
            return added > 0;
        }

        private static bool AddCrashlyticsRunScript(PBXProject project, string text)
        {
            if (text.Contains(CrashlyticsPhaseName))
                return false;

            string mainTarget = project.GetUnityMainTargetGuid();

            // Crashlytics'in SPM ile indirilen "run" betigi; DWARF_DSYM_FOLDER_PATH'teki tum dSYM'leri yukler
            const string script = "\"${BUILD_DIR%/Build/*}/SourcePackages/checkouts/firebase-ios-sdk/Crashlytics/run\"";
            var inputs = new List<string>
            {
                "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}",
                "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Resources/DWARF/${PRODUCT_NAME}",
                "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Info.plist",
                "$(TARGET_BUILD_DIR)/$(UNLOCALIZED_RESOURCES_FOLDER_PATH)/GoogleService-Info.plist",
                "$(TARGET_BUILD_DIR)/$(EXECUTABLE_PATH)"
            };

            project.AddShellScriptBuildPhase(mainTarget, CrashlyticsPhaseName, "/bin/sh", script, inputs);

            // Betik derleme klasorundeki dosyalari okuyabilsin
            project.SetBuildProperty(mainTarget, "ENABLE_USER_SCRIPT_SANDBOXING", "NO");
            project.SetBuildProperty(mainTarget, "DEBUG_INFORMATION_FORMAT", "dwarf-with-dsym");

            Debug.Log("[FlowBlast] FirebaseSpmFix: Crashlytics dSYM yukleme adimi eklendi.");
            return true;
        }
    }
}
#endif
