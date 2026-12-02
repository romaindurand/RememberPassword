using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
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
        private const string Version = "1.3.0";

        private static Plugin instance;
        private readonly RememberCheckbox checkboxStyle = new RememberCheckbox();
        private Harmony harmony;
        private PasswordStore fileStore;
        private LinuxKeyring keyring;
        private Attempt attempt;
        private ContinueMenu continueMenu;

        private void Awake()
        {
            Logger.LogInfo($"RememberPassword {Info.Metadata.Version} loaded ({Info.Metadata.GUID}).");
            Action<string> warn = message => Logger.LogWarning(message);
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                fileStore = new PasswordStore(Path.Combine(Paths.ConfigPath, Guid), warn,
                    (data, key) => ProtectedData.Protect(data, key, DataProtectionScope.CurrentUser),
                    (data, key) => ProtectedData.Unprotect(data, key, DataProtectionScope.CurrentUser));
            }
            else if (Application.platform == RuntimePlatform.LinuxPlayer)
            {
                keyring = new LinuxKeyring(warn);
                string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                    Environment.SpecialFolderOption.DoNotVerify);
                if (!string.IsNullOrEmpty(localData))
                    fileStore = new PasswordStore(Path.Combine(localData, Guid), warn);
            }
            else
            {
                Logger.LogWarning("RememberPassword supports Windows and Linux clients.");
                return;
            }

            continueMenu = new ContinueMenu(Config.Bind("Continue", "LastSession", "",
                "The character and destination used by the Continue button."), warn);
            instance = this;
            harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            continueMenu?.Detach();
            CloseAttempt();
            instance = null;
        }

        private void OpenPrompt(ZNet network, ZRpc rpc, string server, PasswordAttempt password, IPasswordStore store)
        {
            if (!network.m_passwordDialog)
                return;

            GuiInputField input = network.m_passwordDialog.GetComponentInChildren<GuiInputField>(true);
            if (!input || !input.textComponent)
                return;

            bool french = Localization.instance.GetSelectedLanguage() == "French";
            string caption = french ? "Mémoriser le mot de passe" : "Remember password";
            if (store.IsPlaintext)
                caption = french ? "Mémoriser (en clair)" : "Remember password (plain text)";
            Toggle checkbox = checkboxStyle.Create(input, caption);
            checkbox.SetIsOnWithoutNotify(false);
            checkbox.onValueChanged.AddListener(_ => input.ActivateInputField());
            attempt = new Attempt(network, rpc, server, password, store, input, checkbox);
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
            internal readonly IPasswordStore Store;
            internal readonly GuiInputField Input;
            internal readonly Toggle Checkbox;
            internal readonly Navigation OriginalNavigation;

            internal Attempt(ZNet network, ZRpc rpc, string server, PasswordAttempt password, IPasswordStore store,
                GuiInputField input = null, Toggle checkbox = null)
            {
                Network = network;
                Rpc = rpc;
                Server = server;
                Password = password;
                Store = store;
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
            private static void Prefix(FejdStartup __instance, bool ___m_startingWorld, World ___m_world,
                List<PlayerProfile> ___m_profiles, int ___m_profileIndex)
            {
                Toggle template = __instance.m_samePlatformOnlyToggleJoinPanel;
                if (!template)
                    template = __instance.m_crossplayServerToggle;
                instance.checkboxStyle.CaptureStyle(template);

                if (___m_profiles != null && ___m_profileIndex >= 0 && ___m_profileIndex < ___m_profiles.Count)
                {
                    instance.continueMenu.Record(___m_profiles[___m_profileIndex],
                        ___m_startingWorld ? ___m_world : null, __instance.GetServerToJoin());
                }
            }
        }

        [HarmonyPatch(typeof(FejdStartup), "Start")]
        private static class MainMenu
        {
            private static void Postfix(FejdStartup __instance) => instance.continueMenu.Attach(__instance);
        }

        [HarmonyPatch(typeof(FejdStartup), "OnLanguageChange")]
        private static class MenuLanguageChanged
        {
            private static void Postfix() => instance.continueMenu.UpdateLabel();
        }

        [HarmonyPatch(typeof(FejdStartup), "OnSavesModified")]
        private static class MenuSavesChanged
        {
            private static void Postfix() => instance.continueMenu.Refresh();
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

                IPasswordStore store;
                string saved;
                if (instance.keyring != null && instance.keyring.TryRead(server, out saved))
                {
                    store = instance.keyring;
                }
                else
                {
                    store = instance.fileStore;
                    if (store == null)
                        return;
                    saved = store.Read(server);
                }

                var password = new PasswordAttempt(saved);
                if (password.HasSavedPassword)
                {
                    instance.attempt = new Attempt(__instance, __0, server, password, store);
                    // This branch keeps the native salt setup and calls SendPeerInfo without opening the dialog.
                    __1 = false;
                }
                else
                {
                    instance.OpenPrompt(__instance, __0, server, password, store);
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
                    current.Store.Save(current.Server, current.Password.PasswordToSave);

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
                if (rejected != null && current.Store.Read(current.Server) == rejected)
                    current.Store.Forget(current.Server);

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
