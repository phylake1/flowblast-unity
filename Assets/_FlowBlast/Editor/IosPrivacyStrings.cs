#if UNITY_IOS
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace FlowBlast.Editor
{
    /// <summary>
    /// iOS build sonrasi Info.plist ve yerellestirme ayarlari:
    ///  1. Apple takip izni (ATT) penceresindeki aciklama metni Ingilizce ve Turkce olarak eklenir.
    ///     iOS, telefonun diline gore dogru metni gosterir (en.lproj / tr.lproj icindeki InfoPlist.strings).
    ///  2. Uygulamanin desteklenen dilleri (en, tr) Info.plist'e yazilir; boylece iOS Turkce metinleri kullanir.
    ///  3. ITSAppUsesNonExemptEncryption = NO: uygulama ozel sifreleme kullanmiyor (sadece sistemin HTTPS'i).
    ///     Bu olmadan her TestFlight/App Store yuklemesinde ihracat uyumu sorusu sorulur.
    /// Google Mobile Ads ve Firebase adimlarindan sonra calisir; tekrar calistiginda ayni seyi iki kez eklemez.
    /// </summary>
    public sealed class IosPrivacyStrings : IPostprocessBuildWithReport
    {
        private const string TrackingKey = "NSUserTrackingUsageDescription";
        private const string Folder = "SlidePopLocalization";

        // Apple, metnin verinin NE icin kullanildigini acikca soylemesini istiyor; belirsiz metin red sebebi.
        private const string TrackingEn =
            "Your device's advertising identifier will be used to show you more relevant ads. This keeps SlidePop free.";
        private const string TrackingTr =
            "Cihazının reklam tanımlayıcısı sana daha ilgili reklamlar göstermek için kullanılacak. Bu sayede SlidePop ücretsiz kalır.";

        public int callbackOrder => 999;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            string buildPath = report.summary.outputPath;
            UpdateInfoPlist(buildPath);
            AddLocalizedStrings(buildPath);
        }

        private static void UpdateInfoPlist(string buildPath)
        {
            string plistPath = Path.Combine(buildPath, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            PlistElementDict root = plist.root;

            // Varsayilan (Ingilizce) metin; dil dosyasi bulunamazsa bu gosterilir
            root.SetString(TrackingKey, TrackingEn);
            root.SetString("CFBundleDevelopmentRegion", "en");

            PlistElementArray languages = root.CreateArray("CFBundleLocalizations");
            languages.AddString("en");
            languages.AddString("tr");

            root.SetBoolean("ITSAppUsesNonExemptEncryption", false);

            plist.WriteToFile(plistPath);
        }

        private static void AddLocalizedStrings(string buildPath)
        {
            WriteStrings(buildPath, "en", TrackingEn);
            WriteStrings(buildPath, "tr", TrackingTr);

            string projPath = PBXProject.GetPBXProjectPath(buildPath);
            var project = new PBXProject();
            project.ReadFromFile(projPath);
            string mainTarget = project.GetUnityMainTargetGuid();

            bool changed = false;
            foreach (string lang in new[] { "en", "tr" })
            {
                string relative = Folder + "/" + lang + ".lproj";
                if (!string.IsNullOrEmpty(project.FindFileGuidByProjectPath(relative)))
                    continue;

                // Klasor referansi: Xcode klasoru adiyla (en.lproj / tr.lproj) uygulamanin icine kopyalar
                string guid = project.AddFolderReference(relative, relative);
                project.AddFileToBuild(mainTarget, guid);
                changed = true;
            }

            if (changed)
                project.WriteToFile(projPath);

            Debug.Log("[FlowBlast] IosPrivacyStrings: ATT metni (EN/TR) ve dil ayarlari eklendi.");
        }

        private static void WriteStrings(string buildPath, string lang, string tracking)
        {
            string dir = Path.Combine(buildPath, Folder, lang + ".lproj");
            Directory.CreateDirectory(dir);

            var sb = new StringBuilder();
            sb.Append('"').Append(TrackingKey).Append("\" = \"").Append(Escape(tracking)).Append("\";\n");
            sb.Append("\"CFBundleDisplayName\" = \"SlidePop\";\n");

            File.WriteAllText(Path.Combine(dir, "InfoPlist.strings"), sb.ToString(), new UTF8Encoding(false));
        }

        private static string Escape(string value)
        {
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
#endif
