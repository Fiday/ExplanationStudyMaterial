using System.Collections;
using System.IO;
using UnityEngine;

public class AssetBundleLoader : MonoBehaviour
{
    [Header("Absolute or relative to project root")]
    public string bundlesFolder = "ChunkBundles\\14"; 

    [Header("Instantiate settings")]
    public bool instantiateAssets = true;
    public Vector3 startPosition = Vector3.zero;
    public Vector3 offset = new Vector3(0, 0, 0);

    private int _spawnIndex = 0;

    private void Start()
    {
        Debug.Log("[AsyncBundleFolderLoader] Starting to load bundles...");
        StartCoroutine(LoadAllBundlesInFolder());
    }

    private IEnumerator LoadAllBundlesInFolder()
    {
        // look for bundles in the streaming assets folder
        // get streaming assets path
        
        string fullPath = Application.streamingAssetsPath + Path.DirectorySeparatorChar + bundlesFolder;
        
        Debug.Log($"[AsyncBundleFolderLoader] Full bundles folder path: {fullPath}");
        
        if (!Directory.Exists(fullPath))
        {
            Debug.LogWarning($"[AsyncBundleFolderLoader] Bundles folder does not exist: {fullPath}");
            yield break;
        }

        // Get every file in the folder (you can filter here)
        var files = Directory.GetFiles(fullPath,"*.bundle");

        Debug.Log($"[AsyncBundleFolderLoader] Found {files.Length} files.");
        // Option 1: load them one after another (simpler)
        
        StartCoroutine(LoadSingleBundleAsync(files[0]));
        
        

        /*foreach (var file in files)
        {
            StartCoroutine(LoadSingleBundleAsync(file));
            
        }*/
    }

    private IEnumerator LoadSingleBundleAsync(string bundlePath)
    {
        // Kick off async load
        var bundleRequest = AssetBundle.LoadFromFileAsync(bundlePath);
        yield return bundleRequest;

        AssetBundle bundle = bundleRequest.assetBundle;
        if (bundle == null)
        {
            Debug.LogWarning($"[AsyncBundleFolderLoader] Could not load bundle: {bundlePath}");
            yield break;
        }

        Debug.Log($"[AsyncBundleFolderLoader] Loaded bundle: {bundle.name} ({bundlePath})");

        // Get all asset names in this bundle
        //string[] assetNames = bundle.GetAllAssetNames();

        var request = bundle.LoadAllAssetsAsync();

        var loadedAsset = request.asset;

        // try to instantiate if it's a prefab / GameObject
        if (instantiateAssets && loadedAsset is GameObject go)
        {
            Vector3 pos = startPosition + _spawnIndex * offset;
            Instantiate(go, pos, Quaternion.identity);
            _spawnIndex++;
        }
        
        
        
        /*
        // Load each asset async
        foreach (var assetName in assetNames)
        {
            var assetRequest = bundle.LoadAssetAsync<Object>(assetName);
            yield return assetRequest;

            var loadedAsset = assetRequest.asset;

            // try to instantiate if it's a prefab / GameObject
            if (instantiateAssets && loadedAsset is GameObject go)
            {
                Vector3 pos = startPosition + _spawnIndex * offset;
                Instantiate(go, pos, Quaternion.identity);
                _spawnIndex++;
                Debug.Log($"[AsyncBundleFolderLoader] Instantiated {assetName}");
            }
        }*/

        // Free bundle file data, keep instantiated stuff
        bundle.Unload(false);
    }
}