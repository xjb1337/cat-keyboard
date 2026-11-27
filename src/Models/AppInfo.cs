using System.Reflection;

[assembly: AssemblyTitle("猫猫敲键盘 (CatKeyboard)")]
[assembly: AssemblyProduct("CatKeyboard")]
[assembly: AssemblyDescription("Lightweight pure-vector desktop cat keyboard widget")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]
[assembly: AssemblyInformationalVersion("2.1.0")]

namespace CatKeyboard.Models
{
    public static class AppInfo
    {
        public const string Version = "2.1.0";
        public const string GitHubOwner = "xjb1337";
        public const string GitHubRepo = "cat-keyboard";
        public const string WindowsAssetName = "CatKeyboard.exe";

        public static string ReleasesApiUrl
        {
            get
            {
                return "https://api.github.com/repos/" + GitHubOwner + "/" + GitHubRepo + "/releases/latest";
            }
        }

        public static string ReleasesPageUrl
        {
            get
            {
                return "https://github.com/" + GitHubOwner + "/" + GitHubRepo + "/releases";
            }
        }
    }
}
