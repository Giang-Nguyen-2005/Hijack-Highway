using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Installed only by p04_copy.py.
public sealed class P04BuildReport : IPostprocessBuildWithReport
{
    public int callbackOrder => 1000;
    public void OnPostprocessBuild(BuildReport report)
    {
        string name = Path.Combine(Application.dataPath,"..","P04-"+report.summary.platform);
        File.WriteAllText(name+"-summary.txt", $"Output bytes: {report.summary.totalSize}\nOptions: {report.summary.options}\n");
        using var file = new StreamWriter(name+"-packed.csv");
        file.WriteLine("bytes,path");
        foreach (var group in report.packedAssets)
            foreach (var entry in group.contents)
                file.WriteLine(entry.packedSize + ",\"" + (entry.sourceAssetPath ?? "").Replace("\"","\"\"") + "\"");
    }
}

