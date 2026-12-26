using System;
using System.Linq;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace Kixha
{
    public sealed partial class Plugin
    {
        const string Prefix = "__Kixha__";
        const string PackProperty = "Kixha.RCE";
        object lastRoom;
        string advertised,
            peerState;
        float nextReport,
            nextPublish;
        CardInfo[] liveDeck;
        int pickNumber;

        void PatchMatch()
        {
            Hook("CardChoice", "Start", nameof(ChoiceReady));
            Hook("CardChoice", "Pick", nameof(CheckPick), true);
            Hook("CardChoice", "SpawnUniqueCard", nameof(BeforeOffer), true);
            // Count instantiated offers on both peers. SpawnUniqueCard may recurse on duplicates.
            var instantiate = AccessTools
                .GetDeclaredMethods(typeof(PhotonNetwork))
                .Single(m => m.Name == "NetworkInstantiate" && m.GetParameters().Length == 3);
            patch.Patch(
                instantiate,
                postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterOffer))
            );
            Hook("Photon.Pun.DefaultPool", "Instantiate", nameof(BeforeReceive), true);
            ui.Trial = TestDraw;
        }

        static void ChoiceReady(CardChoice __instance)
        {
            if (!self || !self.ready)
                return;
            try
            {
                self.BindScene(__instance);
            }
            catch (Exception ex)
            {
                self.Logger.LogError(ex);
                self.ui.Error(ex);
            }
        }

        void BindScene(CardChoice current)
        {
            if (!current || current.cards == null || current.cards.Length == 0)
                return;
            if (choice == current && sceneId == current.GetInstanceID())
                return;
            var originals = current
                .cards.Where(c => c && !c.name.StartsWith(Prefix, StringComparison.Ordinal))
                .ToArray();
            if (originals.Length == 0)
                return;
            choice = current;
            stock = originals;
            sceneId = current.GetInstanceID();
            ReadLibrary();
            UpgradeSources(ui.Data, ui.Library);
            Install(active, false);
        }

        // Never replace the random choice or the game's exclusion rules.
        // Check immediately before a roll, also for the first offer after a new scene.
        static void BeforeOffer(CardChoice __instance)
        {
            if (!self || !self.ready)
                return;
            try
            {
                self.BindScene(__instance);
                self.RestoreDeck(__instance);
            }
            catch (Exception ex)
            {
                self.Logger.LogError(ex);
            }
        }

        static void CheckPick(CardChoice __instance, GameObject __0)
        {
            if (__0 || !self || !self.ready)
                return;
            BeforeOffer(__instance);
            try
            {
                self.SyncRoom();
            }
            catch (Exception ex)
            {
                self.Logger.LogWarning(ex.Message);
            }
            self.pickNumber++;
            self.Logger.LogInfo(
                $"Pick {self.pickNumber} pack={self.ui.ActiveCode} cards={__instance.cards.Length} custom={self.created.Count} peers={self.peerState ?? "local"}"
            );
        }

        static void AfterOffer(GameObject __result)
        {
            if (!self || !__result || self.created.Count == 0 || !__result.GetComponent<CardInfo>())
                return;
            bool customCard = self.custom.ContainsKey(Key(__result));
            self.ui.Offers++;
            if (customCard)
                self.ui.CustomOffers++;
            if (customCard || self.ui.Offers % 5 == 0)
                self.Logger.LogInfo(
                    $"Offers pack={self.ui.ActiveCode} custom={self.ui.CustomOffers}/{self.ui.Offers} latest={Key(__result)}"
                );
        }

        // A remote player can receive the card before calling Pick locally.
        static bool BeforeReceive(DefaultPool __instance, string __0)
        {
            if (
                !self
                || !self.ready
                || __0 == null
                || !__0.StartsWith(Prefix, StringComparison.Ordinal)
            )
                return true;
            try
            {
                var scene = CardChoice.instance;
                if (!scene)
                    return false;
                self.BindScene(scene);
                self.RestoreDeck(scene);
                if (
                    self.custom.ContainsKey(__0)
                    && __instance.ResourceCache.TryGetValue(__0, out var source)
                    && source
                )
                    return true;
                self.WarnPeer("카드팩이 다릅니다   ·   같은 파일을 Import하세요");
            }
            catch (Exception ex)
            {
                self.Logger.LogError(ex);
            }
            return false;
        }

        void RestoreDeck(CardChoice scene)
        {
            if (!scene || scene != choice || created.Count == 0)
                return;
            // Rebuild only if Unity unloaded the templates. A routine list reset must
            // keep player state and all running scripts alive.
            if (!root || created.Any(c => !c))
            {
                Install(active, false);
                return;
            }
            var cards = scene.cards;
            bool needsMerge = cards == null || cards.Length < created.Count;
            var offset = (cards?.Length ?? 0) - created.Count;
            for (int i = 0; !needsMerge && i < created.Count; i++)
                needsMerge = cards[offset + i] != created[i];
            if (!needsMerge && cards != liveDeck)
                for (int i = 0; i < offset; i++)
                    if (!cards[i] || cards[i].name.StartsWith(Prefix, StringComparison.Ordinal))
                    {
                        needsMerge = true;
                        break;
                    }
            if (needsMerge)
            {
                var keep = (cards ?? Array.Empty<CardInfo>())
                    .Where(c => c && !c.name.StartsWith(Prefix, StringComparison.Ordinal))
                    .ToList();
                if (keep.Count == 0)
                    keep.AddRange(stock.Cast<CardInfo>());
                keep.AddRange(created.Cast<CardInfo>());
                scene.cards = keep.ToArray();
            }
            liveDeck = scene.cards;
            int repaired = 0;
            if (PhotonNetwork.PrefabPool is DefaultPool current)
            {
                pool = current.ResourceCache;
                foreach (var entry in created)
                {
                    var name = entry.name;
                    if (
                        !current.ResourceCache.TryGetValue(name, out var src)
                        || src != entry.gameObject
                    )
                    {
                        current.ResourceCache[name] = entry.gameObject;
                        repaired++;
                    }
                }
            }
            if (needsMerge || repaired > 0)
            {
                ui.Registered = created.Count;
                Logger.LogInfo(
                    $"Restored match deck {scene.cards.Length} custom={created.Count} Photon={repaired}"
                );
            }
        }

        void WarnPeer(string text)
        {
            ui.RoomWarning = text;
            ui.RoomUntil = Time.unscaledTime + 7f;
            Logger.LogWarning(text);
        }

        void SyncRoom()
        {
            var room = PhotonNetwork.CurrentRoom;
            if (room == null || PhotonNetwork.OfflineMode)
            {
                if (lastRoom != null)
                    ui.RoomUntil = 0;
                lastRoom = null;
                advertised = peerState = null;
                return;
            }
            bool joined = !ReferenceEquals(lastRoom, room);
            if (joined)
            {
                lastRoom = room;
                advertised = peerState = null;
                nextReport = Time.unscaledTime + 4f;
                nextPublish = 0;
                pickNumber = 0;
                ui.Offers = ui.CustomOffers = 0;
                RestoreDeck(choice as CardChoice);
            }
            string stamp = ui.ActiveCode + "." + created.Count;
            if (
                Time.unscaledTime >= nextPublish
                && PhotonNetwork.LocalPlayer != null
                && (
                    advertised != stamp
                    || PhotonNetwork.LocalPlayer.CustomProperties[PackProperty] as string != stamp
                )
            )
            {
                nextPublish = Time.unscaledTime + 2f;
                if (
                    PhotonNetwork.LocalPlayer.SetCustomProperties(
                        new ExitGames.Client.Photon.Hashtable { { PackProperty, stamp } }
                    )
                )
                    advertised = stamp;
            }
            var others = PhotonNetwork.PlayerListOthers;
            int ok = 0,
                missing = 0;
            foreach (var actor in others)
            {
                var other = actor.CustomProperties[PackProperty] as string;
                if (string.IsNullOrEmpty(other))
                    missing++;
                else if (other == stamp)
                    ok++;
            }
            string state = Pack.PeerStatus(others.Length, ok, missing);
            if (state == peerState || missing > 0 && Time.unscaledTime < nextReport)
                return;
            peerState = state;
            Logger.LogInfo($"Room pack={stamp} peers={state} matched={ok}/{others.Length}");
            if (state == "different")
                WarnPeer("카드팩 불일치   ·   같은 파일을 Import하세요");
            else if (state == "unknown" && (created.Count > 0 || edits.Count > 0))
                WarnPeer("상대 카드팩 확인 불가   ·   모드 버전을 확인하세요");
            else if (state == "matched" && (created.Count > 0 || edits.Count > 0))
            {
                ui.RoomWarning = "카드팩 일치   ·   커스텀 " + created.Count + "장";
                ui.RoomUntil = Time.unscaledTime + 4f;
            }
        }

        string TestDraw()
        {
            var scene = choice as CardChoice;
            if (!scene)
                return "카드 목록을 준비 중입니다";
            RestoreDeck(scene);
            if (created.Count == 0)
                return "적용된 커스텀 카드가 없습니다";
            var draw = AccessTools.Method(typeof(CardChoice), "GetRanomCard");
            var saved = UnityEngine.Random.state;
            int hits = 0;
            try
            {
                UnityEngine.Random.InitState(172904);
                for (int i = 0; i < 1000; i++)
                {
                    var card = (GameObject)draw.Invoke(scene, null);
                    if (card && custom.ContainsKey(Key(card)))
                        hits++;
                }
            }
            finally
            {
                UnityEngine.Random.state = saved;
            }
            var cache = PhotonNetwork.PrefabPool as DefaultPool;
            int linked = created.Count(c =>
                cache != null
                && cache.ResourceCache.TryGetValue(c.name, out var v)
                && v == c.gameObject
            );
            return $"등록 {created.Count}장    ·    Photon {linked}장    ·    1,000회 중 커스텀 {hits}회";
        }
    }
}
