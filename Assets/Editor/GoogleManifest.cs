using System.IO;
using UnityEditor.Android;
using UnityEngine;

// Thêm intent-filter deep link OAuth Google vào activity Unity khi generate Gradle project.
public class GoogleManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 99;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(manifest)) return;
        string xml = File.ReadAllText(manifest);
        if (xml.Contains("oauth2redirect")) return;
        const string filter =
            "\n      <intent-filter>\n" +
            "        <action android:name=\"android.intent.action.VIEW\" />\n" +
            "        <category android:name=\"android.intent.category.DEFAULT\" />\n" +
            "        <category android:name=\"android.intent.category.BROWSABLE\" />\n" +
            "        <data android:scheme=\"com.shuttlebreaker.game\" android:path=\"/oauth2redirect\" />\n" +
            "      </intent-filter>";
        int idx = xml.IndexOf("</intent-filter>");
        if (idx < 0) return;
        xml = xml.Insert(idx + "</intent-filter>".Length, filter);
        File.WriteAllText(manifest, xml);
        Debug.Log("GOOGLE_MANIFEST deep link injected: " + manifest);
    }
}
