using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ShellGF.Editor.WebGL
{
    /// <summary>WebGL 构建前后自动清理旧 Build 哈希残留，并向 index.html 注入全端满屏自适应 CSS（隐藏底栏）、防缩放规则、高分屏 DPR 上限（≤ 2）及 loader 防缓存参数。</summary>
    public sealed class WebGLTouchGuardPostBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string StyleMarker = "shellgf-mobile-touch-guard";
        private const string NoCacheMeta =
            "<meta http-equiv=\"Cache-Control\" content=\"no-cache, no-store, must-revalidate\">" +
            "<meta http-equiv=\"Pragma\" content=\"no-cache\">" +
            "<meta http-equiv=\"Expires\" content=\"0\">";
        private const string StyleBlock =
            "<style id=\"shellgf-mobile-touch-guard\">" +
            "html,body{width:100%;height:100%;margin:0;padding:0;overflow:hidden;background:#000;}" +
            "#unity-container{position:fixed!important;inset:0!important;left:0!important;top:0!important;width:100%!important;height:100%!important;transform:none!important;}" +
            "#unity-canvas{width:100%!important;height:100%!important;display:block;}" +
            "#unity-footer{display:none!important;}" +
            "html,body,#unity-canvas{touch-action:none;user-select:none;-webkit-user-select:none;-webkit-touch-callout:none;overscroll-behavior:none;}" +
            "</style>";

        private const string VersionCheckMarker = "shellgf-version-check";
        private const string DprMarker = "shellgf-dpr-cap";
        private const string DprLine = "config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, 2); // shellgf-dpr-cap";
        private static readonly Regex LoaderUrlRegex = new Regex(
            @"(var\s+loaderUrl\s*=\s*buildUrl\s*\+\s*""/[^""?]+\.loader\.js)(?:\?v=[^""]*)?("";)",
            RegexOptions.Compiled);

        public int callbackOrder => 100;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL)
                return;

            string buildDir = Path.Combine(report.summary.outputPath, "Build");
            if (!Directory.Exists(buildDir))
                return;

            int removed = 0;
            foreach (string file in Directory.GetFiles(buildDir))
            {
                File.Delete(file);
                removed++;
            }
            if (removed > 0)
                Debug.Log($"[ShellGF WebGL] 构建前已自动清理旧 Build 目录下 {removed} 个残留文件。");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL)
                return;

            string indexPath = Path.Combine(report.summary.outputPath, "index.html");
            if (!File.Exists(indexPath))
                return;

            string html = File.ReadAllText(indexPath, Encoding.UTF8);
            bool changed = false;

            string safeVersion = Regex.Replace(PlayerSettings.bundleVersion ?? "1.0", @"[^0-9A-Za-z._-]", string.Empty);
            if (string.IsNullOrEmpty(safeVersion)) safeVersion = "1.0";
            string buildTag = $"{safeVersion}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";

            string versionJsonPath = Path.Combine(report.summary.outputPath, "version.json");
            File.WriteAllText(versionJsonPath, $"{{\"tag\":\"{buildTag}\"}}", new UTF8Encoding(false));

            if (!html.Contains(StyleMarker))
            {
                int headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
                if (headEnd >= 0)
                {
                    html = html.Insert(headEnd, "  " + NoCacheMeta + "\n  " + StyleBlock + "\n  ");
                    changed = true;
                }
            }

            if (!html.Contains(VersionCheckMarker))
            {
                int headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
                if (headEnd >= 0)
                {
                    string versionScript =
                        $"<script id=\"{VersionCheckMarker}\">" +
                        $"(function(){{try{{if(location.protocol==='file:'||typeof fetch!=='function')return;" +
                        $"var localTag='{buildTag}';" +
                        $"fetch('version.json?t='+Date.now(),{{cache:'no-store'}})" +
                        $".then(function(r){{return r.ok?r.json():null;}})" +
                        $".then(function(d){{if(!d||!d.tag||d.tag===localTag)return;" +
                        $"var u=new URL(location.href);" +
                        $"if(u.searchParams.get('_sgv')===d.tag)return;" +
                        $"try{{if(sessionStorage.getItem('_sgv')===d.tag)return;sessionStorage.setItem('_sgv',d.tag);}}catch(e){{}}" +
                        $"u.searchParams.set('_sgv',d.tag);location.replace(u.toString());}})" +
                        $".catch(function(){{}});}}catch(e){{}}}})();" +
                        "</script>";
                    html = html.Insert(headEnd, "  " + versionScript + "\n  ");
                    changed = true;
                }
            }

            if (!html.Contains(DprMarker))
            {
                const string defaultDprComment = "// config.devicePixelRatio = 1;";
                if (html.Contains(defaultDprComment))
                {
                    html = html.Replace(defaultDprComment, DprLine);
                    changed = true;
                }
                else
                {
                    int createIdx = html.IndexOf("createUnityInstance(", StringComparison.Ordinal);
                    if (createIdx >= 0)
                    {
                        html = html.Insert(createIdx, DprLine + "\n        ");
                        changed = true;
                    }
                }
            }

            string patchedLoader = LoaderUrlRegex.Replace(html, $"$1?v={safeVersion}$2");
            if (patchedLoader != html)
            {
                html = patchedLoader;
                changed = true;
            }

            if (changed)
            {
                File.WriteAllText(indexPath, html, new UTF8Encoding(false));
                Debug.Log($"[ShellGF WebGL] 已自动向 index.html 注入全端满屏 CSS、防缩放规则、DPR 上限（≤ 2）、loader 防缓存（v={safeVersion}）及 version.json 自动检新（tag={buildTag}）。");
            }
        }
    }
}
