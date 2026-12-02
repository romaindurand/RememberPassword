using System;
using System.IO;
using BepInEx;
using GUIFramework;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace RememberPassword
{
    [BepInPlugin(Guid, "RememberPassword", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Guid = "fr.romaindurand.rememberpassword";
        private const string Version = "1.1.0";

        private static Plugin instance;
        private readonly RememberCheckbox checkboxStyle = new RememberCheckbox();
        private Harmony harmony;
        private PasswordStore store;
        private Attempt attempt;

        private void Awake()
        {
            Logger.LogInfo($"RememberPassword {Info.Metadata.Version} loaded ({Info.Metadata.GUID}).");
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                Logger.LogWarning("RememberPassword requires Windows to protect saved passwords.");
                return;
            }

            store = new PasswordStore(Path.Combine(Paths.ConfigPath, Guid), message => Logger.LogWarning(message));
            instance = this;
            harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            CloseAttempt();
            instance = null;
        }

        private void OpenPrompt(ZNet network, ZRpc rpc, string server, PasswordAttempt password)
        {
            if (!network.m_passwordDialog)
                return;

            GuiInputField input = network.m_passwordDialog.GetComponentInChildren<GuiInputField>(true);
            if (!input || !input.textComponent)
                return;

            string caption = Localization.instance.GetSelectedLanguage() == "French"
                ? "Mémoriser le mot de passe"
                : "Remember password";
            Toggle checkbox = checkboxStyle.Create(input, caption);
            checkbox.SetIsOnWithoutNotify(false);
            checkbox.onValueChanged.AddListener(_ => input.ActivateInputField());
            attempt = new Attempt(network, rpc, server, password, input, checkbox);
        }

        private void CloseAttempt()
        {
            if (attempt == null)
                return;

            if (attempt.Input)
                attempt.Input.navigation = attempt.OriginalNavigation;
            if (attempt.Checkbox)
            {
                attempt.Checkbox.gameObject.SetActive(false);
                Destroy(attempt.Checkbox.gameObject);
            }
            attempt = null;
        }

        private sealed class Attempt
        {
            internal readonly ZNet Network;
            internal readonly ZRpc Rpc;
            internal readonly string Server;
            internal readonly PasswordAttempt Password;
            internal readonly GuiInputField Input;
            internal readonly Toggle Checkbox;
            internal readonly Navigation OriginalNavigation;

            internal Attempt(ZNet network, ZRpc rpc, string server, PasswordAttempt password,
                GuiInputField input = null, Toggle checkbox = null)
            {
                Network = network;
                Rpc = rpc;
                Server = server;
                Password = password;
                Input = input;
                Checkbox = checkbox;

                if (!input)
                    return;

                OriginalNavigation = input.navigation;
                Navigation navigation = OriginalNavigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnDown = checkbox;
                input.navigation = navigation;
            }
        }

        [HarmonyPatch(typeof(FejdStartup), "TransitionToMainScene")]
        private static class MenuStyle
        {
            private static void Prefix(FejdStartup __instance)
            {
                Toggle template = __instance.m_samePlatformOnlyToggleJoinPanel;
                if (!template)
                    template = __instance.m_crossplayServerToggle;
                instance.checkboxStyle.CaptureStyle(template);
            }
        }

        [HarmonyPatch(typeof(ZNet), "RPC_ClientHandshake")]
        private static class PasswordDialog
        {
            private static void Prefix(ZNet __instance, ZRpc __0, ref bool __1, string ___m_serverPlayFabPlayerId,
                ulong ___m_serverSteamID, string ___m_serverHost, int ___m_serverHostPort)
            {
                if (__instance.IsServer())
                    return;

                instance.CloseAttempt();
                if (!__1 || !string.IsNullOrEmpty(FejdStartup.ServerPassword))
                    return;

                string server = ServerIdentity.FromConnection(___m_serverPlayFabPlayerId, ___m_serverSteamID,
                    ___m_serverHost, ___m_serverHostPort);
                if (server == null)
                    return;

                var password = new PasswordAttempt(instance.store.Read(server));
                if (password.HasSavedPassword)
                {
                    instance.attempt = new Attempt(__instance, __0, server, password);
                    // This branch keeps the native salt setup and calls SendPeerInfo without opening the dialog.
                    __1 = false;
                }
                else
                {
                    instance.OpenPrompt(__instance, __0, server, password);
                }
            }
        }

        [HarmonyPatch(typeof(ZNet), "SendPeerInfo")]
        private static class PasswordSubmitted
        {
            private static void Prefix(ZNet __instance, ZRpc __0, ref string __1)
            {
                Attempt current = instance.attempt;
                if (current != null && current.Network == __instance && current.Rpc == __0)
                    __1 = current.Password.Submit(__1, current.Checkbox && current.Checkbox.isOn);
            }
        }

        [HarmonyPatch(typeof(ZNet), "RPC_PeerInfo")]
        private static class ConnectionAccepted
        {
            private static void Postfix(ZNet __instance, ZRpc __0)
            {
                Attempt current = instance.attempt;
                if (current == null || current.Network != __instance || current.Rpc != __0
                    || ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected)
                    return;

                if (current.Password.PasswordToSave != null)
                    instance.store.Save(current.Server, current.Password.PasswordToSave);

                instance.CloseAttempt();
            }
        }

        [HarmonyPatch(typeof(ZNet), "RPC_Error")]
        private static class ConnectionRejected
        {
            private static void Postfix(ZNet __instance, ZRpc __0, int __1)
            {
                Attempt current = instance.attempt;
                if (current == null || current.Network != __instance || current.Rpc != __0)
                    return;

                string rejected = current.Password.RejectedPassword(__1 == (int)ZNet.ConnectionStatus.ErrorPassword);
                if (rejected != null && instance.store.Read(current.Server) == rejected)
                    instance.store.Forget(current.Server);

                instance.CloseAttempt();
            }
        }

        [HarmonyPatch(typeof(ZNet), "OnDestroy")]
        private static class ConnectionClosed
        {
            private static void Prefix(ZNet __instance)
            {
                if (instance.attempt?.Network == __instance)
                    instance.CloseAttempt();
            }
        }
    }
}
