using System.Reflection;
using System.Runtime.InteropServices;

// Shown in Explorer → Properties → Details and read by SmartScreen, winget and the installer.
[assembly: AssemblyTitle(AppInfo.Name)]
[assembly: AssemblyProduct(AppInfo.Name)]
[assembly: AssemblyDescription("Brightness and contrast control for every connected monitor")]
[assembly: AssemblyCompany("Thanaphat Panmas")]
[assembly: AssemblyCopyright("Copyright © 2026 Thanaphat Panmas. MIT License.")]
[assembly: AssemblyVersion(AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(AppInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(AppInfo.Version)]
[assembly: ComVisible(false)]
