using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using Splatform;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RememberPassword
{
    internal sealed class ContinueMenu
    {
        private static readonly AccessTools.FieldRef<FejdStartup, Button[]> MenuButtons =
            AccessTools.FieldRefAccess<FejdStartup, Button[]>("m_menuButtons");
        private static readonly AccessTools.FieldRef<FejdStartup, Button> SelectedButton =
            AccessTools.FieldRefAccess<FejdStartup, Button>("m_menuSelectedButton");
        private static readonly AccessTools.FieldRef<FejdStartup, List<PlayerProfile>> Profiles =
            AccessTools.FieldRefAccess<FejdStartup, List<PlayerProfile>>("m_profiles");
        private static readonly AccessTools.FieldRef<FejdStartup, int> ProfileIndex =
            AccessTools.FieldRefAccess<FejdStartup, int>("m_profileIndex");
        private static readonly AccessTools.FieldRef<FejdStartup, ServerJoinData> QueuedServer =
            AccessTools.FieldRefAccess<FejdStartup, ServerJoinData>("m_queuedJoinServer");
        private static readonly AccessTools.FieldRef<FejdStartup, World> SelectedWorld =
            AccessTools.FieldRefAccess<FejdStartup, World>("m_world");

        private readonly ConfigEntry<string> lastSession;
        private readonly Action<string> warn;
        private FejdStartup menu;
        private Button start;
        private Button button;
        private Selectable next;
        private Navigation startNavigation;
        private Navigation nextNavigation;
        private TMP_Text label;

        internal ContinueMenu(ConfigEntry<string> lastSession, Action<string> warn)
        {
            this.lastSession = lastSession;
            this.warn = warn;
        }

        internal void Attach(FejdStartup startup)
        {
            if (menu == startup && button)
                return;

            Detach();
            Button[] native = MenuButtons(startup);
            start = native == null ? null : Array.Find(native, candidate => candidate && candidate.name == "Start game");
            if (!start)
                return;

            menu = startup;
            startNavigation = start.navigation;
            next = startNavigation.selectOnDown;
            if (next)
                nextNavigation = next.navigation;

            button = UnityEngine.Object.Instantiate(start, start.transform.parent, false);
            button.name = "RememberPassword Continue";
            button.transform.SetSiblingIndex(start.transform.GetSiblingIndex() + 1);
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Resume);
            label = button.GetComponentInChildren<TMP_Text>(true);
            UpdateLabel();
            Refresh();
        }

        internal void Detach()
        {
            if (menu && button)
            {
                SetAvailable(false);
                button.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(button.gameObject);
            }
            menu = null;
            start = null;
            button = null;
            next = null;
            label = null;
        }

        internal void UpdateLabel()
        {
            if (label)
                label.text = Localization.instance.GetSelectedLanguage() == "French" ? "CONTINUER" : "CONTINUE";
        }

        internal void Refresh()
        {
            if (menu && button)
                SetAvailable(TryResolve(out _, out _, out _, out _));
        }

        internal void Record(PlayerProfile profile, World world, ServerJoinData server)
        {
            if (profile == null || string.IsNullOrEmpty(profile.GetFilename()))
                return;

            string filename = profile.GetFilename();
            long playerId = profile.GetPlayerID();
            ResumeSelection selection = null;

            if (world != null)
            {
                if (world.m_uid == 0)
                    return;
                selection = new ResumeSelection(filename, playerId, ResumeKind.World, world.m_name, world.m_uid);
            }
            else if (server.IsValid)
            {
                switch (server.m_type)
                {
                    case ServerJoinDataType.SteamUser:
                        string steamId = ((ulong)server.SteamUser.m_joinUserID).ToString(CultureInfo.InvariantCulture);
                        selection = new ResumeSelection(filename, playerId, ResumeKind.Steam, steamId);
                        break;
                    case ServerJoinDataType.PlayFabUser:
                        selection = new ResumeSelection(filename, playerId, ResumeKind.Crossplay,
                            server.PlayFabUser.m_remotePlayerId, owner: server.m_owner.ToString() ?? "");
                        break;
                    case ServerJoinDataType.Dedicated:
                        selection = new ResumeSelection(filename, playerId, ResumeKind.Dedicated,
                            server.Dedicated.GetHost(), port: server.Dedicated.m_port);
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(selection?.Target))
                return;

            try
            {
                lastSession.Value = selection.Encode();
                if (menu && button)
                    SetAvailable(true);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                warn("Couldn't save the last character and session for Continue.");
            }
        }

        private void SetAvailable(bool available)
        {
            button.interactable = available;

            var buttons = new List<Button>(MenuButtons(menu));
            buttons.Remove(button);
            if (available)
                buttons.Insert(buttons.IndexOf(start) + 1, button);
            MenuButtons(menu) = buttons.ToArray();

            Navigation fromStart = startNavigation;
            if (available)
                fromStart.selectOnDown = button;
            start.navigation = fromStart;

            Navigation fromContinue = startNavigation;
            fromContinue.selectOnUp = start;
            button.navigation = fromContinue;

            if (next && nextNavigation.selectOnUp == start)
            {
                Navigation fromNext = nextNavigation;
                if (available)
                    fromNext.selectOnUp = button;
                next.navigation = fromNext;
            }

            if (!available && SelectedButton(menu) == button)
                SelectedButton(menu) = start;
        }

        private void Resume()
        {
            if (!menu || !menu.m_menuList.activeInHierarchy)
                return;

            if (!TryResolve(out List<PlayerProfile> profiles, out int index, out World world, out ServerJoinData server))
            {
                SetAvailable(false);
                return;
            }

            menu.OnStartGame();
            Profiles(menu) = profiles;
            ProfileIndex(menu) = index;
            QueuedServer(menu) = server;
            menu.OnCharacterStart();

            if (world == null)
                return;

            SelectedWorld(menu) = world;
            menu.m_openServerToggle.SetIsOnWithoutNotify(false);
            menu.m_publicServerToggle.SetIsOnWithoutNotify(false);
            menu.OnWorldStart();
        }

        private bool TryResolve(out List<PlayerProfile> profiles, out int index, out World world, out ServerJoinData server)
        {
            profiles = null;
            index = -1;
            world = null;
            server = ServerJoinData.None;
            ResumeSelection selection = ResumeSelection.Decode(lastSession.Value);
            if (selection == null)
                return false;

            profiles = SaveSystem.GetAllPlayerProfiles();
            index = profiles.FindIndex(profile => selection.MatchesProfile(profile.GetFilename(), profile.GetPlayerID()));
            if (index < 0)
                return false;

            switch (selection.Kind)
            {
                case ResumeKind.World:
                    world = SaveSystem.GetWorldList().Find(candidate => selection.MatchesWorld(candidate.m_name, candidate.m_uid));
                    return world != null;
                case ResumeKind.Steam:
                    if (selection.TryGetSteamId(out ulong id))
                        server = new ServerJoinData(new ServerJoinDataSteamUser(id));
                    break;
                case ResumeKind.Crossplay:
                    if (!PlatformUserID.TryParse(selection.Owner, out PlatformUserID owner))
                        owner = PlatformUserID.None;
                    server = new ServerJoinData(new ServerJoinDataPlayFabUser(selection.Target), owner);
                    break;
                case ResumeKind.Dedicated:
                    server = new ServerJoinData(new ServerJoinDataDedicated(selection.Target, selection.Port));
                    break;
            }

            return server.IsValid;
        }
    }
}
