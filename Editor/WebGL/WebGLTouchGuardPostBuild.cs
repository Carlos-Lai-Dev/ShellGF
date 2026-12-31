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
    /// <summary>
    /// WebGL 构建前后自动清理旧 Build 哈希残留，并向 index.html 注入：
    /// 1) 静态移动端 viewport、全端满屏自适应 CSS（隐藏底栏）与防缩放规则；
    /// 2) 兼容 HarmonyOS/OpenHarmony 的移动端 UA 检测与全端 DPR 上限（移动端 ≤ 1.5、桌面 ≤ 2）；
    /// 3) 页内可视化启动/错误浮层（替代常被移动 WebView 静默拦截的 alert）、webglcontextlost 恢复监听与首屏就绪桥接；
    /// 4) loader 防缓存参数与 version.json 自动检新脚本。
    /// </summary>
    public sealed class WebGLTouchGuardPostBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string StyleMarker = "shellgf-mobile-touch-guard";
        private const string ViewportMeta =
            "<meta name=\"viewport\" content=\"width=device-width, height=device-height, initial-scale=1.0, maximum-scale=1.0, user-scalable=no, viewport-fit=cover\">";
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
            "#shellgf-boot-status{position:fixed;left:50%;bottom:14%;transform:translateX(-50%);z-index:9998;display:none;padding:8px 16px;border-radius:6px;background:rgba(13,20,38,0.88);border:1px solid rgba(41,173,255,0.55);color:#FFF1E8;font:14px/1.4 -apple-system,BlinkMacSystemFont,'PingFang SC','Microsoft YaHei',sans-serif;letter-spacing:1px;pointer-events:none;white-space:nowrap;}" +
            "#shellgf-error-overlay{position:fixed;inset:0;z-index:9999;display:none;align-items:center;justify-content:center;padding:24px;box-sizing:border-box;background:rgba(6,10,22,0.94);color:#FFF1E8;font-family:-apple-system,BlinkMacSystemFont,'PingFang SC','Microsoft YaHei',sans-serif;}" +
            "#shellgf-error-card{max-width:420px;width:100%;padding:22px 20px;border-radius:10px;background:#121b33;border:1px solid #29ADFF;box-shadow:0 8px 28px rgba(0,0,0,0.55);text-align:center;}" +
            "#shellgf-error-title{margin:0 0 10px;font-size:18px;font-weight:700;color:#FFEC27;}" +
            "#shellgf-error-msg{margin:0 0 16px;font-size:13px;line-height:1.6;color:#C2C3C7;word-break:break-word;white-space:pre-wrap;}" +
            "#shellgf-error-btn{appearance:none;border:0;border-radius:6px;padding:10px 24px;font-size:15px;font-weight:700;background:#29ADFF;color:#0b1326;cursor:pointer;}" +
            "</style>";

        private const string VersionCheckMarker = "shellgf-version-check";
        private const string RuntimeGuardMarker = "shellgf-runtime-guard";
        private const string DprMarker = "shellgf-dpr-cap";
        private const string UniversalDprSnippet =
            "var __sgIsMobile = /iPhone|iPad|iPod|Android|HarmonyOS|OpenHarmony|HMSCore|Mobile/i.test(navigator.userAgent); // shellgf-dpr-cap\n" +
            "        config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, __sgIsMobile ? 1.5 : 2);";

        private static readonly Regex LoaderUrlRegex = new Regex(
            @"(var\s+loaderUrl\s*=\s*buildUrl\s*\+\s*""/[^""?]+\.loader\.js)(?:\?v=[^""]*)?("";)",
            RegexOptions.Compiled);
        private static readonly Regex MobileUaRegex = new Regex(
            @"/iPhone\|iPad\|iPod\|Android/i",
            RegexOptions.Compiled);
        private static readonly Regex AlertCatchRegex = new Regex(
            @"\.catch\(\(message\)\s*=>\s*\{\s*alert\(message\);\s*\}\);",
            RegexOptions.Compiled);

        private const string RuntimeGuardBlock =
            "<div id=\"shellgf-boot-status\">正在加载游戏资源...</div>\n" +
            "    <div id=\"shellgf-error-overlay\">" +
            "<div id=\"shellgf-error-card\">" +
            "<div id=\"shellgf-error-title\">页面加载异常</div>" +
            "<div id=\"shellgf-error-msg\"></div>" +
            "<button id=\"shellgf-error-btn\" type=\"button\" onclick=\"location.reload()\">重新加载</button>" +
            "</div></div>\n" +
            "    <script id=\"shellgf-runtime-guard\">\n" +
            "      (function(){\n" +
            "        var bootEl = document.getElementById('shellgf-boot-status');\n" +
            "        var errOverlay = document.getElementById('shellgf-error-overlay');\n" +
            "        var errTitle = document.getElementById('shellgf-error-title');\n" +
            "        var errMsg = document.getElementById('shellgf-error-msg');\n" +
            "        var firstReady = false;\n" +
            "        var bootFailsafeTimer = null;\n" +
            "        function friendlyMsg(raw){\n" +
            "          var s = String(raw || '未知错误');\n" +
            "          if (/WebGL\\s*2/i.test(s)) return '当前设备浏览器不支持 WebGL 2.0 图形接口，请升级系统 WebView / 浏览器后重试。\\n(' + s + ')';\n" +
            "          if (/Out of memory|Cannot enlarge memory/i.test(s)) return '设备可用运行内存不足，请关闭后台应用后重新进入。\\n(' + s + ')';\n" +
            "          if (/Failed to fetch|NetworkError|404|timeout/i.test(s)) return '网络资源加载失败，请检查网络后点击重新加载。\\n(' + s + ')';\n" +
            "          return s;\n" +
            "        }\n" +
            "        window.__shellgfSetBootStatus = function(text){\n" +
            "          if (firstReady || !bootEl) return;\n" +
            "          bootEl.textContent = text || '正在加载游戏资源...';\n" +
            "          bootEl.style.display = 'block';\n" +
            "          if (bootFailsafeTimer) clearTimeout(bootFailsafeTimer);\n" +
            "          bootFailsafeTimer = setTimeout(function(){ if (bootEl) bootEl.style.display = 'none'; }, 12000);\n" +
            "        };\n" +
            "        window.__shellgfOnFirstScreenReady = function(){\n" +
            "          firstReady = true;\n" +
            "          if (bootFailsafeTimer) { clearTimeout(bootFailsafeTimer); bootFailsafeTimer = null; }\n" +
            "          if (bootEl) bootEl.style.display = 'none';\n" +
            "        };\n" +
            "        window.__shellgfShowError = function(msg, title){\n" +
            "          if (bootEl) bootEl.style.display = 'none';\n" +
            "          var lb = document.getElementById('unity-loading-bar');\n" +
            "          if (lb) lb.style.display = 'none';\n" +
            "          if (errTitle) errTitle.textContent = title || '画面启动失败';\n" +
            "          if (errMsg) errMsg.textContent = friendlyMsg(msg);\n" +
            "          if (errOverlay) errOverlay.style.display = 'flex';\n" +
            "        };\n" +
            "        var cv = document.getElementById('unity-canvas');\n" +
            "        if (cv) {\n" +
            "          cv.addEventListener('webglcontextlost', function(e){\n" +
            "            if (e && e.preventDefault) e.preventDefault();\n" +
            "            window.__shellgfShowError('图形渲染上下文中断（可能是设备显存紧张或切换后台导致），请点击重新加载。', '画面已中断');\n" +
            "          }, false);\n" +
            "          cv.addEventListener('webglcontextrestored', function(){\n" +
            "            if (errOverlay) errOverlay.style.display = 'none';\n" +
            "          }, false);\n" +
            "        }\n" +
            "      })();\n" +
            "    </script>\n";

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

            if (html.IndexOf("name=\"viewport\"", StringComparison.OrdinalIgnoreCase) < 0)
            {
                int headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
                if (headEnd >= 0)
                {
                    html = html.Insert(headEnd, "  " + ViewportMeta + "\n  ");
                    changed = true;
                }
            }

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

            if (!html.Contains(RuntimeGuardMarker))
            {
                int firstScript = html.IndexOf("<script>", StringComparison.OrdinalIgnoreCase);
                if (firstScript >= 0)
                {
                    html = html.Insert(firstScript, RuntimeGuardBlock + "    ");
                    changed = true;
                }
            }

            string patchedUa = MobileUaRegex.Replace(html, "/iPhone|iPad|iPod|Android|HarmonyOS|OpenHarmony|HMSCore|Mobile/i");
            if (patchedUa != html)
            {
                html = patchedUa;
                changed = true;
            }

            if (!html.Contains(DprMarker))
            {
                int createIdx = html.IndexOf("createUnityInstance(", StringComparison.Ordinal);
                if (createIdx >= 0)
                {
                    html = html.Insert(createIdx, UniversalDprSnippet + "\n        ");
                    changed = true;
                }
            }

            string patchedAlert = AlertCatchRegex.Replace(html, ".catch((message) => { if (window.__shellgfShowError) window.__shellgfShowError(message); else alert(message); });");
            if (patchedAlert != html)
            {
                html = patchedAlert;
                changed = true;
            }

            const string loadingBarHide = "loadingBar.style.display = \"none\";";
            const string bootStatusCall = "window.__shellgfSetBootStatus(\"正在加载游戏资源...\")";
            const string loadingBarTransition =
                "loadingBar.style.display = \"none\";\n                if (window.__shellgfSetBootStatus) " + bootStatusCall + ";";
            if (html.Contains(loadingBarHide) && !html.Contains(bootStatusCall))
            {
                html = html.Replace(loadingBarHide, loadingBarTransition);
                changed = true;
            }

            const string scriptSrcLine = "script.src = loaderUrl;";
            const string scriptSrcWithOnError =
                "script.src = loaderUrl;\n      script.onerror = function() { if (window.__shellgfShowError) window.__shellgfShowError('核心加载脚本下载失败（' + loaderUrl + '），请检查网络后重试。'); };";
            if (html.Contains(scriptSrcLine) && !html.Contains("script.onerror"))
            {
                html = html.Replace(scriptSrcLine, scriptSrcWithOnError);
                changed = true;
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
                Debug.Log($"[ShellGF WebGL] 已向 index.html 注入移动端 viewport、HarmonyOS UA 适配、全端 DPR 上限（移动≤1.5/桌面≤2）、页内错误与上下文丢失浮层、loader 防缓存（v={safeVersion}）及 version.json 自动检新（tag={buildTag}）。");
            }
        }
    }
}
