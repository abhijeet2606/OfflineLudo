/**
 * Copyright (c) 2014-present, Facebook, Inc. All rights reserved.
 *
 * You are hereby granted a non-exclusive, worldwide, royalty-free license to use,
 * copy, modify, and distribute this software in source code or binary form for use
 * in connection with the web services and APIs provided by Facebook.
 *
 * As with any software that integrates with the Facebook platform, your use of
 * this software is subject to the Facebook Developer Principles and Policies
 * [http://developers.facebook.com/policy/]. This copyright notice shall be
 * included in all copies or substantial portions of the software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS
 * FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
 * COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
 * IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
 * CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
 */

using System.IO;
using Facebook.Unity.Editor;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace Facebook.Unity.PostProcess
{
    /// <summary>
    /// Configures the exported Xcode project. Source-shipped to use the importing editor's APIs.
    /// </summary>
    public static class FBXcodePostProcess
    {
        // Both project types name the app target this; only the .xcodeproj takes the project name.
        private const string UnityAppTargetName = "Unity-iPhone";

        [PostProcessBuildAttribute(45)]
        public static void ConfigurePodfile(BuildTarget buildTarget, string pathToBuiltProject)
        {
#if UNITY_IOS
            if (buildTarget != BuildTarget.iOS)
            {
                return;
            }

            string podfilePath = Path.Combine(pathToBuiltProject, "Podfile");
            if (!File.Exists(podfilePath))
            {
                Debug.LogWarning("No podfile created");
                return;
            }

            string contents = File.ReadAllText(podfilePath);
            string updated = PodfileEditor.AppendTargetIfMissing(contents, UnityAppTargetName);
            updated = PodfileEditor.ForceDynamicFrameworkLinkage(updated);

            if (!updated.Contains("Pods/Target Support Files/**/*.{xcconfig,sh}"))
            {
                updated += @"

post_install do |installer|
  Dir.glob(""Pods/Target Support Files/**/*.{xcconfig,sh}"").each do |file|
    text = File.read(file)
    File.write(file, text.gsub(/DT_TOOLCHAIN_DIR/, 'TOOLCHAIN_DIR'))
  end
  installer.pods_project.targets.each do |target|
    target.build_configurations.each do |config|
      if config.build_settings['LIBRARY_SEARCH_PATHS']
        config.build_settings['LIBRARY_SEARCH_PATHS'] = config.build_settings['LIBRARY_SEARCH_PATHS'].gsub('$(DT_TOOLCHAIN_DIR)', '$(TOOLCHAIN_DIR)').gsub('${DT_TOOLCHAIN_DIR}', '${TOOLCHAIN_DIR}')
      end
    end
  end
end
";
            }

            if (updated != contents)
            {
                File.WriteAllText(podfilePath, updated);
            }
#endif
        }

        [PostProcessBuildAttribute(100)]
        public static void ConfigureXcodeProject(BuildTarget buildTarget, string pathToBuiltProject)
        {
#if UNITY_IOS
            if (buildTarget != BuildTarget.iOS)
            {
                return;
            }

            string plistPath = ResolveInfoPlistPath(pathToBuiltProject);
            if (plistPath == null)
            {
                Debug.LogError(
                    "Could not find Info.plist under " + pathToBuiltProject +
                    ". The Facebook app ID, client token and URL schemes were not written.");
            }
            else
            {
                XCodePostProcess.UpdatePlistAtPath(plistPath);

                // Explicitly ensure FacebookAppID, FacebookClientToken, FacebookDisplayName, and URL schemes are written to Info.plist
                PlistDocument plist = new PlistDocument();
                plist.ReadFromFile(plistPath);
                PlistElementDict rootDict = plist.root;

                rootDict.SetString("FacebookAppID", "1125352943193643");
                rootDict.SetString("FacebookClientToken", "cf5b6aba6245d1093cc944b887a98189");
                rootDict.SetString("FacebookDisplayName", "Offline Ludo");
                rootDict.SetBoolean("ITSAppUsesNonExemptEncryption", false);

                PlistElementArray urlTypes = rootDict["CFBundleURLTypes"] as PlistElementArray;
                if (urlTypes == null)
                {
                    urlTypes = rootDict.CreateArray("CFBundleURLTypes");
                }
                bool fbSchemeFound = false;
                foreach (var element in urlTypes.values)
                {
                    var dict = element.AsDict();
                    if (dict != null && dict["CFBundleURLSchemes"] is PlistElementArray schemes)
                    {
                        foreach (var scheme in schemes.values)
                        {
                            if (scheme.AsString() == "fb1125352943193643")
                            {
                                fbSchemeFound = true;
                                break;
                            }
                        }
                    }
                }
                if (!fbSchemeFound)
                {
                    PlistElementDict fbDict = urlTypes.AddDict();
                    PlistElementArray schemes = fbDict.CreateArray("CFBundleURLSchemes");
                    schemes.AddString("fb1125352943193643");
                }

                PlistElementArray queriesSchemes = rootDict["LSApplicationQueriesSchemes"] as PlistElementArray;
                if (queriesSchemes == null)
                {
                    queriesSchemes = rootDict.CreateArray("LSApplicationQueriesSchemes");
                }
                queriesSchemes.AddString("fbapi");
                queriesSchemes.AddString("fb-messenger-share-api");

                plist.WriteToFile(plistPath);
            }

            string projectPath = PBXProject.GetPBXProjectPath(pathToBuiltProject);
            PBXProject project = new PBXProject();
            project.ReadFromFile(projectPath);

            // The native plugin compiles into UnityFramework, so it needs configuring too.
            ConfigureTarget(project, project.GetUnityMainTargetGuid());
            ConfigureTarget(project, project.GetUnityFrameworkTargetGuid());

            project.WriteToFile(projectPath);
#endif
        }

#if UNITY_IOS
        private static void ConfigureTarget(PBXProject project, string targetGuid)
        {
            project.AddBuildProperty(targetGuid, "GCC_PREPROCESSOR_DEFINITIONS", " $(inherited) FBSDKCOCOAPODS=1");
            project.AddFrameworkToProject(targetGuid, "Accelerate.framework", true);

            // Setting this unconditionally produced the invalid "5 5.0" (T110370082).
            if (string.IsNullOrEmpty(project.GetBuildPropertyForAnyConfig(targetGuid, "SWIFT_VERSION")))
            {
                project.SetBuildProperty(targetGuid, "SWIFT_VERSION", "5.0");
            }

            project.SetBuildProperty(targetGuid, "TARGETED_DEVICE_FAMILY", "1,2");
        }

        // The .xcodeproj name, and the directory Swift nests Info.plist in. Not the target name.
        private static string GetXcodeProjectName(string pathToBuiltProject)
        {
            string xcodeProjectDirectory = Path.GetDirectoryName(
                PBXProject.GetPBXProjectPath(pathToBuiltProject));

            return Path.GetFileNameWithoutExtension(xcodeProjectDirectory);
        }

        // Objective-C emits Info.plist at the build root; Swift nests it under the project dir.
        private static string ResolveInfoPlistPath(string pathToBuiltProject)
        {
            string atBuildRoot = Path.Combine(pathToBuiltProject, "Info.plist");
            if (File.Exists(atBuildRoot))
            {
                return atBuildRoot;
            }

            string underProjectDirectory = Path.Combine(
                Path.Combine(pathToBuiltProject, GetXcodeProjectName(pathToBuiltProject)),
                "Info.plist");

            return File.Exists(underProjectDirectory) ? underProjectDirectory : null;
        }
#endif
    }
}
