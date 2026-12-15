using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    /// <summary>
    /// Unity MCP 常出现 HTTP 健康但 instances 为空；启动时尝试拉起 WebSocket/HTTP 桥。
    /// </summary>
    [InitializeOnLoad]
    public static class ForceMcpBridgeConnect
    {
        static ForceMcpBridgeConnect()
        {
            EditorApplication.delayCall += () => _ = TryConnectAsync();
        }

        [MenuItem("Tools/Stealth Prototype/Force Unity MCP Bridge Connect")]
        public static void MenuConnect() => _ = TryConnectAsync();

        static async Task TryConnectAsync()
        {
            try
            {
                var asm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => a.GetName().Name == "MCPForUnity.Editor");
                if (asm == null)
                {
                    Debug.LogWarning("[MCPBridge] MCPForUnity.Editor 程序集未加载。");
                    return;
                }

                // Prefer TransportManager via MCPServiceLocator if present
                var locator = asm.GetType("MCPForUnity.Editor.Services.MCPServiceLocator");
                object transportManager = null;
                if (locator != null)
                {
                    var prop = locator.GetProperty("TransportManager", BindingFlags.Public | BindingFlags.Static)
                               ?? locator.GetProperty("Transport", BindingFlags.Public | BindingFlags.Static);
                    transportManager = prop?.GetValue(null);
                    if (transportManager == null)
                    {
                        var method = locator.GetMethods(BindingFlags.Public | BindingFlags.Static)
                            .FirstOrDefault(m => m.Name.Contains("Transport") && m.GetParameters().Length == 0);
                        transportManager = method?.Invoke(null, null);
                    }
                }

                if (transportManager == null)
                {
                    var tmType = asm.GetType("MCPForUnity.Editor.Services.Transport.TransportManager");
                    if (tmType != null)
                    {
                        transportManager = tmType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                        if (transportManager == null)
                            transportManager = Activator.CreateInstance(tmType);
                    }
                }

                if (transportManager == null)
                {
                    Debug.LogWarning("[MCPBridge] 找不到 TransportManager。");
                    return;
                }

                var modeType = asm.GetType("MCPForUnity.Editor.Services.Transport.TransportMode")
                               ?? transportManager.GetType().Assembly.GetTypes()
                                   .FirstOrDefault(t => t.Name == "TransportMode");
                if (modeType == null || !modeType.IsEnum)
                {
                    Debug.LogWarning("[MCPBridge] 找不到 TransportMode。");
                    return;
                }

                object mode = null;
                foreach (var name in new[] { "Http", "HTTP", "WebSocket", "Websocket" })
                {
                    try
                    {
                        mode = Enum.Parse(modeType, name, ignoreCase: true);
                        break;
                    }
                    catch
                    {
                        // try next
                    }
                }

                if (mode == null)
                {
                    Debug.LogWarning("[MCPBridge] TransportMode 无 Http/WebSocket 枚举值: " + string.Join(",", Enum.GetNames(modeType)));
                    return;
                }

                var start = transportManager.GetType().GetMethod("StartAsync", new[] { modeType })
                            ?? transportManager.GetType().GetMethods().FirstOrDefault(m => m.Name == "StartAsync");
                if (start == null)
                {
                    Debug.LogWarning("[MCPBridge] TransportManager.StartAsync 不存在。");
                    return;
                }

                object result = start.GetParameters().Length == 1
                    ? start.Invoke(transportManager, new[] { mode })
                    : start.Invoke(transportManager, null);

                if (result is Task task)
                {
                    await task.ConfigureAwait(true);
                    var resultProp = task.GetType().GetProperty("Result");
                    var ok = resultProp != null ? resultProp.GetValue(task) : null;
                    Debug.Log($"[MCPBridge] StartAsync({mode}) => {ok ?? "done"}");
                }
                else
                {
                    Debug.Log($"[MCPBridge] StartAsync({mode}) => {result}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MCPBridge] 连接尝试失败: " + ex.Message);
            }
        }
    }
}
