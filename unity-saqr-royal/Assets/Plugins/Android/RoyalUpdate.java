package com.saqr.royal.web;

import android.app.Activity;
import android.app.DownloadManager;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Environment;
import com.unity3d.player.UnityPlayer;

/** Downloads a new Saqr Royal APK with Android's download manager and opens the installer. */
public final class RoyalUpdate {
  private static long id = -1;

  public static void start(String url) {
    Activity a = UnityPlayer.currentActivity;
    DownloadManager dm = (DownloadManager) a.getSystemService(Context.DOWNLOAD_SERVICE);
    DownloadManager.Request r = new DownloadManager.Request(Uri.parse(url));
    r.setTitle("Saqr Royal");
    r.setDescription("تحديث جديد");
    r.setMimeType("application/vnd.android.package-archive");
    r.setNotificationVisibility(DownloadManager.Request.VISIBILITY_VISIBLE);
    r.setDestinationInExternalFilesDir(a, Environment.DIRECTORY_DOWNLOADS, "SaqrRoyal-" + System.currentTimeMillis() + ".apk");
    id = dm.enqueue(r);
  }

  /** -2 failed, -1 nothing running, 0..99 percent, 100 done. */
  public static int progress() {
    if (id < 0) return -1;
    DownloadManager dm = (DownloadManager) UnityPlayer.currentActivity.getSystemService(Context.DOWNLOAD_SERVICE);
    Cursor c = dm.query(new DownloadManager.Query().setFilterById(id));
    try {
      if (c == null || !c.moveToFirst()) return -2;
      int status = c.getInt(c.getColumnIndex(DownloadManager.COLUMN_STATUS));
      if (status == DownloadManager.STATUS_SUCCESSFUL) return 100;
      if (status == DownloadManager.STATUS_FAILED) return -2;
      long done = c.getLong(c.getColumnIndex(DownloadManager.COLUMN_BYTES_DOWNLOADED_SO_FAR));
      long total = c.getLong(c.getColumnIndex(DownloadManager.COLUMN_TOTAL_SIZE_BYTES));
      return total > 0 ? (int) Math.min(99, done * 100 / total) : 0;
    } finally { if (c != null) c.close(); }
  }

  public static boolean install() {
    Activity a = UnityPlayer.currentActivity;
    DownloadManager dm = (DownloadManager) a.getSystemService(Context.DOWNLOAD_SERVICE);
    Uri u = dm.getUriForDownloadedFile(id);
    if (u == null) return false;
    Intent i = new Intent(Intent.ACTION_VIEW);
    i.setDataAndType(u, "application/vnd.android.package-archive");
    i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
    a.startActivity(i);
    return true;
  }
}
