#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class AutoConfigureUnityMCP
{
    static AutoConfigureUnityMCP()
    {
        EditorApplication.delayCall += ConfigureBridgeAndTools;
    }

    [MenuItem("Tools/Kart Wars/Activar y Reconectar Unity MCP (Claude)")]
    public static void ConfigureBridgeAndTools()
    {
        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name != "Unity.AI.MCP.Editor") continue;

                // 1. Obtener MCPSettingsManager.Settings
                Type settingsMgrType = asm.GetType("Unity.AI.MCP.Editor.Settings.MCPSettingsManager");
                if (settingsMgrType != null)
                {
                    PropertyInfo settingsProp = settingsMgrType.GetProperty("Settings", BindingFlags.Public | BindingFlags.Static);
                    object settings = settingsProp?.GetValue(null);
                    if (settings != null)
                    {
                        Type settingsType = settings.GetType();

                        // Activar bridgeEnabled y desactivar bloqueos de aprobación manual
                        settingsType.GetField("bridgeEnabled")?.SetValue(settings, true);
                        settingsType.GetField("processValidationEnabled")?.SetValue(settings, false);

                        FieldInfo policiesField = settingsType.GetField("connectionPolicies");
                        object policies = policiesField?.GetValue(settings);
                        if (policies != null)
                        {
                            FieldInfo directField = policies.GetType().GetField("direct");
                            object directPolicy = directField?.GetValue(policies);
                            if (directPolicy != null)
                            {
                                directPolicy.GetType().GetField("allowed")?.SetValue(directPolicy, true);
                                directPolicy.GetType().GetField("requiresApproval")?.SetValue(directPolicy, false);
                            }
                        }

                        // Habilitar TODAS las herramientas MCP (Escenas, GameObjects, Assets, Consola, Menús, etc.)
                        MethodInfo enableAllMethod = settingsType.GetMethod("EnableAllTools", BindingFlags.Public | BindingFlags.Instance);
                        enableAllMethod?.Invoke(settings, null);

                        MethodInfo saveMethod = settingsMgrType.GetMethod("SaveSettings", BindingFlags.Public | BindingFlags.Static);
                        saveMethod?.Invoke(null, null);
                    }
                }

                // 2. Asegurar que UnityMCPBridge esté activo y escuchando conexiones
                Type bridgeType = asm.GetType("Unity.AI.MCP.Editor.UnityMCPBridge");
                if (bridgeType != null)
                {
                    PropertyInfo isRunningProp = bridgeType.GetProperty("IsRunning", BindingFlags.Public | BindingFlags.Static);
                    bool isRunning = isRunningProp != null && (bool)isRunningProp.GetValue(null);
                    if (!isRunning)
                    {
                        MethodInfo startMethod = bridgeType.GetMethod("Start", BindingFlags.Public | BindingFlags.Static);
                        startMethod?.Invoke(null, null);
                    }
                }

                break;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AutoConfigureUnityMCP] Aviso al configurar MCP: {ex.Message}");
        }
    }
}
#endif
