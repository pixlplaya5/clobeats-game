using System;
using System.Threading.Tasks;
using UnityEngine;
using UniGLTF;
using VRM;

public static class VenueRuntimeModelLoader
{
    public static async Task<GameObject> LoadGLTFAsync(string path)
    {
        RuntimeGltfInstance instance = await GltfUtility.LoadAsync(path, new RuntimeOnlyAwaitCaller());
        if (instance == null || instance.Root == null)
        {
            throw new InvalidOperationException("The glTF importer returned no model.");
        }

        return instance.Root;
    }

    public static async Task<GameObject> LoadVRMAsync(string path)
    {
        RuntimeGltfInstance instance = await VrmUtility.LoadAsync(path, new RuntimeOnlyAwaitCaller());
        if (instance == null || instance.Root == null)
        {
            throw new InvalidOperationException("The VRM importer returned no model.");
        }

        return instance.Root;
    }
}
