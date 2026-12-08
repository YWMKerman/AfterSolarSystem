using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ASSCubeHeight
{
    public sealed class PQSMod_ASSCubeHeight : PQSMod_VertexHeightMap
    {
        public string mapXn,mapXp,mapYn,mapYp,mapZn,mapZp;
        public string fallbackMap;
        CubeHeightData cube;
        L16Map fallback;
        bool setupAttempted;
        double effectiveDeformity;
        static readonly object Gate=new object();
        static readonly Dictionary<string,CubeHeightData> Cubes=new Dictionary<string,CubeHeightData>();
        static readonly Dictionary<string,L16Map> Fallbacks=new Dictionary<string,L16Map>();
        static readonly HashSet<string> FailedCubes=new HashSet<string>();

        public override void OnSetup()
        {
            base.OnSetup(); // Original requirements and optional radius scaling.
            effectiveDeformity=scaleDeformityByRadius?(double)(float)(sphere.radius*heightMapDeformity):heightMapDeformity;
            if (setupAttempted) return;
            setupAttempted=true;
            string[] paths={mapXn,mapXp,mapYn,mapYp,mapZn,mapZp};
            string key=String.Join("\n",paths);
            lock(Gate)
            {
                if (Cubes.TryGetValue(key,out cube)) return;
                if (!FailedCubes.Contains(key))
                {
                    try
                    {
                        for(int i=0;i<paths.Length;i++)paths[i]=GameDataPath(paths[i]);
                        cube=CubeHeightData.Read(paths); Cubes.Add(key,cube);
                        Debug.Log("[ASS_CubeHeight] Loaded six " + cube.Size + " L16 faces on CPU; shared across PQS clones and scene changes.");
                        return;
                    }
                    catch(Exception e)
                    {
                        FailedCubes.Add(key);
                        Debug.LogError("[ASS_CubeHeight] Cube load failed; selecting original height fallback. " + e);
                    }
                }
                string fallbackPath=GameDataPath(fallbackMap);
                if (!Fallbacks.TryGetValue(fallbackPath,out fallback))
                {
                    fallback=L16Map.Read(fallbackPath); Fallbacks.Add(fallbackPath,fallback);
                    Debug.LogWarning("[ASS_CubeHeight] Using original L16 heightmap with Mitchell B=1 C=0: " + fallbackMap);
                }
            }
        }
        public override void OnVertexBuildHeight(PQS.VertexBuildData data)
        {
            // Setup performs every allocation and file read. Nothing loads during sampling.
            double height;
            if(cube!=null) height=cube.SampleUV(data.u,data.v);
            else if(fallback!=null) height=fallback.LegacyMitchell(data.u,data.v);
            else throw new InvalidOperationException("ASS cube height has not completed setup; refusing to produce zero terrain.");
            data.vertHeight+=heightMapOffset+effectiveDeformity*height;
        }
        static string GameDataPath(string relative)
        {
            if(String.IsNullOrEmpty(relative)||Path.IsPathRooted(relative))throw new InvalidDataException("Height paths must be relative to GameData.");
            string root=Path.GetFullPath(Path.Combine(KSPUtil.ApplicationRootPath,"GameData"))+Path.DirectorySeparatorChar;
            string full=Path.GetFullPath(Path.Combine(root,relative));
            if(!full.StartsWith(root,StringComparison.Ordinal))throw new InvalidDataException("Height path leaves GameData.");
            return full;
        }
    }
}
