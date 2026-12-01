using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Unity.Core.Logging;

namespace Unity.Core.Editor.Tools
{
    /// <summary>
    /// Mỗi package SE7EN khai báo phiên bản của nó trong code bằng [assembly: Se7enPackage(tên, phiên bản)] để chế độ
    /// chẩn đoán in ra được trên thiết bị. Số đó phải được sửa tay cùng lúc với package.json; lớp này cảnh báo trong
    /// Editor khi hai số lệch nhau, để bản phát hành không in ra phiên bản sai.
    /// </summary>
    internal static class PackageVersionCheck
    {
        [InitializeOnLoadMethod]
        private static void Check()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Se7enPackageAttribute declared;
                try
                {
                    declared = assembly.GetCustomAttribute<Se7enPackageAttribute>();
                }
                catch (Exception)
                {
                    continue;
                }
                if (declared == null) continue;

                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(assembly);
                if (package == null) continue; // code nằm trong Assets/, không phải package

                if (package.name != declared.Name || package.version != declared.Version)
                {
                    Debug.LogWarning($"[SE7EN] Assembly {assembly.GetName().Name} khai báo [assembly: Se7enPackage(\"{declared.Name}\", \"{declared.Version}\")] " +
                        $"nhưng package.json là {package.name} {package.version}. Sửa số trong Runtime/AssemblyInfo.cs của package cho trùng: " +
                        "chế độ chẩn đoán (se7en_debug) đang in ra phiên bản sai.");
                }
            }
        }
    }
}
