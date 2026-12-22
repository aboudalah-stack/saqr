using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>Loads player photos from the web (http/https) into an Image, with a small cache.</summary>
    public static class WebPics
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static async void Load(Image img, string url)
        {
            if (img == null || string.IsNullOrEmpty(url) || !url.StartsWith("http")) return;
            if (!Cache.TryGetValue(url, out var s))
            {
                using (var r = UnityWebRequest.Get(url))
                {
                    var op = r.SendWebRequest();
                    while (!op.isDone) await Task.Yield();
                    if (r.result != UnityWebRequest.Result.Success) return;
                    var tex = new Texture2D(2, 2);
                    if (!tex.LoadImage(r.downloadHandler.data)) return;
                    s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100);
                    Cache[url] = s;
                }
            }
            if (img == null) return;
            img.sprite = s;
            img.color = Color.white;
            img.preserveAspect = false;
            img.gameObject.SetActive(true);
        }
    }
}
