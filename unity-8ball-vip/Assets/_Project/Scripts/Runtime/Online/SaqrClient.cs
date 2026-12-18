using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using PoolVip.Core;
using PoolVip.Core.Online;
using UnityEngine;
using UnityEngine.Networking;

namespace PoolVip.Game
{
    /// <summary>An error the player should see (the Saqr server sends its messages in Arabic).</summary>
    public sealed class SaqrException : Exception
    {
        public readonly long Status;
        public SaqrException(string message, long status = 0) : base(message) { Status = status; }
    }

    /// <summary>
    /// Talks to the Saqr Supabase project: sign-in (guest, Facebook, Google, Apple) with the same accounts as
    /// the Saqr app, the account summary (coins), and the server-side 8-ball tables in the "pool" edge function.
    /// The URL and the public anon key are the same ones the Saqr web app ships (config.js).
    /// </summary>
    public sealed class SaqrClient
    {
        public const string Url = "https://hbfmawewwwmlaqqxjgob.supabase.co";
        public const string AnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6ImhiZm1hd2V3d3dtbGFxcXhqZ29iIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTIyMTg2MTIsImV4cCI6MjEwNzc5NDYxMn0.CEAghWFE0Iqz6bj9iE93NAfyxFyJLlHxV8CijB-tOGc";
        /// <summary>Deep link the browser returns to after Facebook / Google sign-in (must be in Supabase's redirect list).</summary>
        public const string Redirect = "saqrpool://login";

        private const string PrefAccess = "saqr.access", PrefRefresh = "saqr.refresh", PrefExpires = "saqr.expires", PrefUser = "saqr.user";

        public string AccessToken { get; private set; }
        public string RefreshToken { get; private set; }
        public string UserId { get; private set; }
        public long ExpiresAt { get; private set; } // unix seconds
        public SaqrProfile Profile { get; private set; }
        public bool SignedIn => !string.IsNullOrEmpty(RefreshToken);

        public event Action SessionChanged;

        public SaqrClient()
        {
            AccessToken = PlayerPrefs.GetString(PrefAccess, "");
            RefreshToken = PlayerPrefs.GetString(PrefRefresh, "");
            UserId = PlayerPrefs.GetString(PrefUser, "");
            long.TryParse(PlayerPrefs.GetString(PrefExpires, "0"), out long exp);
            ExpiresAt = exp;
        }

        // ------------------------------------------------------------------ sign-in

        /// <summary>Plays as a guest (a new Saqr account kept on this phone).</summary>
        public async Task SignInGuest()
        {
            var res = await Send("POST", "/auth/v1/signup", "{\"data\":{}}", false);
            ApplySession(MiniJson.Obj(res));
        }

        /// <summary>Opens the browser to sign in with a provider; the result comes back through HandleDeepLink.</summary>
        public void SignInWithProvider(string provider)
        {
            string url = Url + "/auth/v1/authorize?provider=" + Uri.EscapeDataString(provider) +
                         "&redirect_to=" + Uri.EscapeDataString(Redirect);
            if (provider == "facebook") url += "&scopes=" + Uri.EscapeDataString("public_profile email");
            if (provider == "google") url += "&prompt=select_account";
            Application.OpenURL(url);
        }

        /// <summary>Reads the tokens from saqrpool://login#access_token=...&amp;refresh_token=... Returns true on success.</summary>
        public bool HandleDeepLink(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith(Redirect, StringComparison.OrdinalIgnoreCase)) return false;
            int hash = url.IndexOf('#');
            int q = url.IndexOf('?');
            string query = hash >= 0 ? url.Substring(hash + 1) : q >= 0 ? url.Substring(q + 1) : "";
            var values = new Dictionary<string, string>();
            foreach (var part in query.Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                values[Uri.UnescapeDataString(part.Substring(0, eq))] = Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
            }
            if (!values.TryGetValue("access_token", out var access) || !values.TryGetValue("refresh_token", out var refresh)) return false;
            long.TryParse(values.TryGetValue("expires_in", out var e) ? e : "3600", out long expiresIn);
            SetSession(access, refresh, Now() + expiresIn, SubjectOf(access));
            return true;
        }

        public void SignOut()
        {
            SetSession("", "", 0, "");
            Profile = null;
        }

        private void ApplySession(Dictionary<string, object> d)
        {
            string access = MiniJson.Str(d, "access_token");
            string refresh = MiniJson.Str(d, "refresh_token");
            if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh)) throw new SaqrException("تعذّر تسجيل الدخول");
            long expiresIn = (long)MiniJson.Num(d, "expires_in", 3600);
            SetSession(access, refresh, Now() + expiresIn, SubjectOf(access));
        }

        private void SetSession(string access, string refresh, long expiresAt, string user)
        {
            AccessToken = access; RefreshToken = refresh; ExpiresAt = expiresAt; UserId = user;
            PlayerPrefs.SetString(PrefAccess, access);
            PlayerPrefs.SetString(PrefRefresh, refresh);
            PlayerPrefs.SetString(PrefExpires, expiresAt.ToString());
            PlayerPrefs.SetString(PrefUser, user);
            PlayerPrefs.Save();
            SessionChanged?.Invoke();
        }

        private async Task<string> Token()
        {
            if (!SignedIn) throw new SaqrException("سجّل الدخول أولاً", 401);
            if (string.IsNullOrEmpty(AccessToken) || Now() > ExpiresAt - 60)
            {
                var res = await Send("POST", "/auth/v1/token?grant_type=refresh_token",
                    MiniJson.Serialize(new Dictionary<string, object> { ["refresh_token"] = RefreshToken }), false);
                ApplySession(MiniJson.Obj(res));
            }
            return AccessToken;
        }

        // ------------------------------------------------------------------ account and tables

        /// <summary>Creates the Saqr player row on first sign-in (same RPC the Saqr app calls), then reads the account.</summary>
        public async Task<SaqrProfile> InitPlayer()
        {
            await Send("POST", "/rest/v1/rpc/init_player", "{}", true);
            return await RefreshProfile();
        }

        public async Task<SaqrProfile> RefreshProfile()
        {
            var res = await Send("POST", "/rest/v1/rpc/me", "{}", true);
            Profile = SaqrProfile.Parse(res) ?? Profile;
            return Profile;
        }

        /// <summary>The player's card: level, games, wins, rank (rpc player_card).</summary>
        public async Task<SaqrCard> Card() => SaqrCard.Parse(await Send("POST", "/rest/v1/rpc/player_card", "{}", true));

        /// <summary>Top 50 by "wealth" (coins + safe) or "level" (rpc leaderboard_kind).</summary>
        public async Task<SaqrLeaderboard> Leaderboard(string kind) =>
            SaqrLeaderboard.Parse(await Send("POST", "/rest/v1/rpc/leaderboard_kind",
                MiniJson.Serialize(new Dictionary<string, object> { ["p_kind"] = kind }), true));

        /// <summary>The Saqr daily gift, once every 20 hours (rpc claim_daily).</summary>
        public async Task<SaqrReward> ClaimDaily()
        {
            var r = SaqrReward.Parse(await Send("POST", "/rest/v1/rpc/claim_daily", "{}", true));
            if (r != null && Profile != null) { Profile.Chips = r.Chips; Profile.NextDaily = r.NextDaily; }
            return r;
        }

        /// <summary>One spin of the Saqr daily wheel, 3 a day (rpc spin_wheel).</summary>
        public async Task<SaqrReward> SpinWheel()
        {
            var r = SaqrReward.Parse(await Send("POST", "/rest/v1/rpc/spin_wheel", "{}", true));
            if (r != null && Profile != null) Profile.Chips = r.Chips;
            return r;
        }

        /// <summary>Calls the server's pool function. Returns null when the server has no table for us.</summary>
        public async Task<ServerView> Pool(Dictionary<string, object> body)
        {
            var res = await Send("POST", "/functions/v1/pool", MiniJson.Serialize(body), true);
            return ServerView.Parse(res);
        }

        public Task<ServerView> PoolAction(string action, params (string key, object value)[] args)
        {
            var body = new Dictionary<string, object> { ["action"] = action };
            foreach (var (k, v) in args) body[k] = v;
            return Pool(body);
        }

        // ------------------------------------------------------------------ HTTP

        private async Task<object> Send(string method, string path, string json, bool auth, bool retried = false)
        {
            string token = auth ? await Token() : null;
            using (var req = new UnityWebRequest(Url + path, method))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json ?? "{}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = 20;
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("apikey", AnonKey);
                req.SetRequestHeader("Authorization", "Bearer " + (token ?? AnonKey));

                var tcs = new TaskCompletionSource<bool>();
                req.SendWebRequest().completed += _ => tcs.TrySetResult(true);
                await tcs.Task;

                long status = req.responseCode;
                string text = req.downloadHandler != null ? req.downloadHandler.text : "";
                if (status == 0) throw new SaqrException("ما في اتصال بالإنترنت");

                object parsed = null;
                try { parsed = MiniJson.Parse(text); } catch (FormatException) { }

                if (status == 401 && auth && !retried)
                {
                    ExpiresAt = 0; // force a token refresh, then try once more
                    return await Send(method, path, json, auth, true);
                }
                if (status >= 400)
                {
                    var d = MiniJson.Obj(parsed);
                    string msg = MiniJson.Str(d, "error") ?? MiniJson.Str(d, "msg") ?? MiniJson.Str(d, "message") ??
                                 MiniJson.Str(d, "error_description") ?? "صار خطأ بالسيرفر، جرّب كمان مرة";
                    if (status == 400 && path.StartsWith("/auth/") && msg.IndexOf("refresh", StringComparison.OrdinalIgnoreCase) >= 0)
                        SignOut();
                    throw new SaqrException(msg, status);
                }
                return parsed;
            }
        }

        private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        /// <summary>The user id ("sub") inside the access token.</summary>
        private static string SubjectOf(string jwt)
        {
            try
            {
                var parts = jwt.Split('.');
                if (parts.Length < 2) return "";
                string p = parts[1].Replace('-', '+').Replace('_', '/');
                p = p.PadRight(p.Length + (4 - p.Length % 4) % 4, '=');
                var payload = MiniJson.Obj(MiniJson.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(p))));
                return MiniJson.Str(payload, "sub") ?? "";
            }
            catch (Exception) { return ""; }
        }
    }
}
