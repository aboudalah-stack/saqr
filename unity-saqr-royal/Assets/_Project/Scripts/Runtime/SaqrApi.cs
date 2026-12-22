using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace SaqrRoyal.Game
{
    /// <summary>An error the player should see (the Saqr server sends its messages in Arabic).</summary>
    public sealed class SaqrException : Exception
    {
        public readonly long Status;
        public SaqrException(string message, long status = 0) : base(message) { Status = status; }
    }

    /// <summary>
    /// Talks to the Saqr Supabase project: sign-in (guest, Facebook, Google, Apple) with the same accounts as
    /// the Saqr app, the account summary (coins), and and the Texas and Pirate vs Lady tables (database functions pt_* and place_bets / settle_round).
    /// The URL and the public anon key are the same ones the Saqr web app ships (config.js).
    /// </summary>
    public sealed class SaqrApi
    {
        public const string Url = "https://hbfmawewwwmlaqqxjgob.supabase.co";
        public const string AnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6ImhiZm1hd2V3d3dtbGFxcXhqZ29iIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTIyMTg2MTIsImV4cCI6MjEwNzc5NDYxMn0.CEAghWFE0Iqz6bj9iE93NAfyxFyJLlHxV8CijB-tOGc";
        /// <summary>Deep link the browser returns to after Facebook / Google sign-in (must be in Supabase's redirect list).</summary>
        public const string Redirect = "saqrroyal://login";

        private const string PrefAccess = "royal.access", PrefRefresh = "royal.refresh", PrefExpires = "royal.expires", PrefUser = "royal.user";

        public string AccessToken { get; private set; }
        public string RefreshToken { get; private set; }
        public string UserId { get; private set; }
        public long ExpiresAt { get; private set; } // unix seconds
        public SaqrProfile Profile { get; private set; }
        public bool SignedIn => !string.IsNullOrEmpty(RefreshToken);

        public event Action SessionChanged;

        public SaqrApi()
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

        /// <summary>Reads the tokens from saqrroyal://login#access_token=...&amp;refresh_token=... Returns true on success.</summary>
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

        /// <summary>True while a Saqr table is open in the web view: that page owns the session then, so no token refresh here.</summary>
        public bool Paused;

        /// <summary>Fresh tokens for the Saqr table web view (same account, no second sign-in).</summary>
        public async Task<string[]> TokensForWeb()
        {
            if (Now() > ExpiresAt - 600) ExpiresAt = 0;
            string access = await Token();
            return new[] { access, RefreshToken };
        }

        /// <summary>Takes back the session from the web view (its refresh token replaced ours).</summary>
        public void AdoptSession(string access, string refresh, long expiresAt)
        {
            if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh)) return;
            SetSession(access, refresh, expiresAt > 0 ? expiresAt : Now() + 3000, SubjectOf(access));
        }

        private async Task<string> Token()
        {
            while (Paused) await Task.Delay(300);
            if (!SignedIn) throw new SaqrException("سجّل الدخول أولاً", 401);
            if (string.IsNullOrEmpty(AccessToken) || Now() > ExpiresAt - 60)
            {
                var res = await Send("POST", "/auth/v1/token?grant_type=refresh_token",
                    MiniJson.Serialize(new Dictionary<string, object> { ["refresh_token"] = RefreshToken }), false);
                ApplySession(MiniJson.Obj(res));
            }
            return AccessToken;
        }

        // ------------------------------------------------------------------ server calls

        /// <summary>Difference between the server clock and this phone (ms), from init_player.</summary>
        public long ClockOffset { get; private set; }
        /// <summary>What init_player last answered (it also holds this round's Pirate bets).</summary>
        public Dictionary<string, object> LastInit { get; private set; }

        public long ServerNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ClockOffset;

        /// <summary>Calls one of the Saqr database functions (the same ones the Saqr app uses).</summary>
        public Task<object> Rpc(string name, Dictionary<string, object> args = null) =>
            Send("POST", "/rest/v1/rpc/" + name, MiniJson.Serialize(args ?? new Dictionary<string, object>()), true);

        /// <summary>Creates the Saqr player row on first sign-in, syncs the clock, then reads the account.</summary>
        public async Task<SaqrProfile> InitPlayer()
        {
            long sent = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var d = MiniJson.Obj(await Rpc("init_player"));
            long back = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (d != null && MiniJson.Get(d, "now") is double now) ClockOffset = (long)now - (sent + back) / 2;
            LastInit = d;
            return await RefreshProfile();
        }

        public async Task<SaqrProfile> RefreshProfile()
        {
            Profile = SaqrProfile.Parse(await Rpc("me")) ?? Profile;
            return Profile;
        }

        /// <summary>Keeps the shown balance in step with what a game call returned.</summary>
        public void SetChips(double chips)
        {
            if (Profile != null && chips >= 0) Profile.Chips = chips;
            ChipsChanged?.Invoke();
        }

        public event Action ChipsChanged;

        public async Task<SaqrReward> ClaimDaily()
        {
            var r = SaqrReward.Parse(await Rpc("claim_daily"));
            if (r != null && Profile != null) { Profile.NextDaily = r.NextDaily; SetChips(r.Chips); }
            return r;
        }

        public async Task<SaqrReward> SpinWheel()
        {
            var r = SaqrReward.Parse(await Rpc("spin_wheel"));
            if (r != null) SetChips(r.Chips);
            return r;
        }

        public async Task<SaqrLeaderboard> Leaderboard(string kind) =>
            SaqrLeaderboard.Parse(await Rpc("leaderboard_kind", new Dictionary<string, object> { ["p_kind"] = kind }));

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
