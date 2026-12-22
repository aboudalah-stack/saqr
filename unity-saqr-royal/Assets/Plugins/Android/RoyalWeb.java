package com.saqr.royal.web;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Color;
import android.net.Uri;
import android.view.KeyEvent;
import android.view.View;
import android.view.ViewGroup;
import android.webkit.JavascriptInterface;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import com.unity3d.player.UnityPlayer;

/**
 * Shows one Saqr table (the Saqr web game) full screen over the Unity game.
 * The page calls SaqrRoyal.close(sessionJson) when the player goes back to the lobby,
 * and Unity gets it in App.OnWebClosed.
 */
public final class RoyalWeb {
  private static FrameLayout box;
  private static WebView web;

  public static void open(final String url) {
    final Activity a = UnityPlayer.currentActivity;
    a.runOnUiThread(new Runnable() { public void run() {
      if (web != null) { web.loadUrl(url); return; }
      box = new FrameLayout(a);
      box.setBackgroundColor(Color.rgb(11, 6, 32));
      web = new WebView(a);
      web.setBackgroundColor(Color.rgb(11, 6, 32));
      WebSettings s = web.getSettings();
      s.setJavaScriptEnabled(true);
      s.setDomStorageEnabled(true);
      s.setMediaPlaybackRequiresUserGesture(false);
      s.setUserAgentString(s.getUserAgentString() + " SaqrRoyal");
      web.setWebChromeClient(new WebChromeClient());
      web.setWebViewClient(new WebViewClient() {
        @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r) {
          Uri u = r.getUrl();
          if ("saqrroyal".equals(u.getScheme())) { closeWith(""); return true; }
          String h = u.getHost();
          if (h != null && (h.endsWith("github.io") || h.endsWith("supabase.co"))) return false;
          try { a.startActivity(new Intent(Intent.ACTION_VIEW, u)); } catch (Exception e) { }
          return true;
        }
      });
      web.addJavascriptInterface(new Bridge(), "SaqrRoyal");
      web.setOnKeyListener(new View.OnKeyListener() {
        public boolean onKey(View v, int code, KeyEvent e) {
          if (code != KeyEvent.KEYCODE_BACK) return false;
          if (e.getAction() == KeyEvent.ACTION_UP)
            web.evaluateJavascript("window.royalBack?royalBack():SaqrRoyal.close('')", null);
          return true;
        }
      });
      box.addView(web, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
      a.addContentView(box, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
      web.setFocusable(true);
      web.requestFocus();
      web.loadUrl(url);
    }});
  }

  public static boolean isOpen() { return web != null; }

  private static void closeWith(final String session) {
    final Activity a = UnityPlayer.currentActivity;
    a.runOnUiThread(new Runnable() { public void run() {
      if (web == null) return;
      ViewGroup p = (ViewGroup) box.getParent();
      if (p != null) p.removeView(box);
      web.loadUrl("about:blank");
      web.destroy();
      web = null; box = null;
      UnityPlayer.UnitySendMessage("Saqr Royal", "OnWebClosed", session == null ? "" : session);
    }});
  }

  private static final class Bridge {
    @JavascriptInterface public void close(String session) { closeWith(session); }
  }
}
