#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEngine;

// A partir do Android 11 o app precisa declarar que consulta o serviço de TTS,
// senão o TextToSpeech não encontra o mecanismo de voz. Este script adiciona
// <queries> no AndroidManifest gerado em cada build, sem precisar de manifest customizado.
public class AndroidTTSManifest : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        if (!File.Exists(manifest))
        {
            Debug.LogWarning("AndroidTTSManifest: AndroidManifest.xml não encontrado em " + manifest);
            return;
        }

        string xml = File.ReadAllText(manifest);
        if (xml.Contains("android.intent.action.TTS_SERVICE")) return;

        const string queries =
            "  <queries>\n" +
            "    <intent>\n" +
            "      <action android:name=\"android.intent.action.TTS_SERVICE\" />\n" +
            "    </intent>\n" +
            "  </queries>\n";

        int pos = xml.IndexOf("<application", System.StringComparison.Ordinal);
        if (pos < 0) pos = xml.LastIndexOf("</manifest>", System.StringComparison.Ordinal);
        if (pos < 0) { Debug.LogWarning("AndroidTTSManifest: formato de manifest inesperado."); return; }

        xml = xml.Insert(pos, queries);
        File.WriteAllText(manifest, xml);
        Debug.Log("AndroidTTSManifest: <queries> TTS_SERVICE adicionado ao manifest.");
    }
}
#endif
