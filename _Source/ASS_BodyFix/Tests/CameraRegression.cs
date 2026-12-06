using System;
using System.Collections.Generic;
using ASSBodyFix;
using UnityEngine;

public static class CameraRegression
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception("Camera regression: " + message);
    }

    private static void Near(Camera camera, float expected, string message)
    {
        Check(Math.Abs(camera.nearClipPlane - expected) <= Math.Max(1e-9f, Math.Abs(expected) * 1e-6f), message);
    }

    private static CelestialBody Body(string name, double radius, float scaledX)
    {
        var body = new CelestialBody {name=name, Radius=radius, scaledBody=new GameObject()};
        body.scaledBody.transform.position = new Vector3 {x=scaledX};
        return body;
    }

    public static int Run()
    {
        checks = 0;
        var didymos = Body("_Didymos", 278.719, 0.2f);
        var dimorphos = Body("_Dimorphos", 56.126, 0.3f);
        var mapCamera = new Camera {name="Map scaled camera", nearClipPlane=0.2f};
        var flightScaled = new Camera {name="Flight scaled camera", nearClipPlane=0.45f, farClipPlane=88888888f};
        var localCamera = new Camera {name="Local flight camera", nearClipPlane=0.31f, farClipPlane=400f};
        float moonNear = (float)(56.126 / 6000.0 * 0.1);
        float primaryNear = (float)(278.719 / 6000.0 * 0.1);
        double originalScale = ScaledSpace.InverseScaleFactor;
        ScaledSpace.InverseScaleFactor = 1.0 / 6000.0;
        FlightGlobals.Bodies = new List<CelestialBody> {didymos, dimorphos};
        PlanetariumCamera.fetch = new PlanetariumCamera {target=new MapObject {celestialBody=null}};
        PlanetariumCamera.Camera = mapCamera;
        ScaledCamera.Instance = new ScaledCamera {cam=flightScaled};
        HighLogic.LoadedScene = GameScenes.FLIGHT;
        MapView.MapIsEnabled = true;
        var addon = new MapCameraFix();
        addon.Awake();
        addon.OnEnable();
        try
        {
            Camera.FirePreCull(localCamera);
            Near(mapCamera, 0.2f, "Unrelated pre-cull does not apply the map fix");
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, moonNear, "Vessel/EVA focus with no celestialBody protects nearby moon");
            Near(localCamera, 0.31f, "Local flight near plane remains unchanged");
            Check(localCamera.farClipPlane == 400f, "Local flight far plane remains unchanged");
            Check(mapCamera.nearClipPlane < primaryNear, "Multiple nearby bodies use the most restrictive near plane");

            PlanetariumCamera.fetch.target = null;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, moonNear, "Missing focus object does not disable nearby-body selection");
            didymos.scaledBody.renderer.enabled = false;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, moonNear, "Disabled primary scaled renderer leaves its rendered moon protected");
            didymos.scaledBody.renderer.enabled = true;
            dimorphos.scaledBody.renderer.enabled = false;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, primaryNear, "Disabled moon renderer falls back to the rendered primary");
            didymos.scaledBody.renderer.enabled = false;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, 0.2f, "No rendered candidate restores the original baseline");

            didymos.scaledBody.renderer.enabled = true;
            dimorphos.scaledBody.renderer.enabled = true;
            dimorphos.scaledBody.activeInHierarchy = false;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, primaryNear, "Inactive scaled GameObject is excluded");
            dimorphos.scaledBody.activeInHierarchy = true;
            mapCamera.cullingMask = 1 << 12;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, 0.2f, "Bodies excluded by camera culling mask are not patched");
            mapCamera.cullingMask = 1 << 9;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, moonNear, "Eligible scaled layer reactivates correction");
            Renderer moonRenderer = dimorphos.scaledBody.renderer;
            dimorphos.scaledBody.renderer = null;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, primaryNear, "Missing scaled renderer is safely excluded");
            dimorphos.scaledBody.renderer = moonRenderer;

            didymos.scaledBody.transform.position = new Vector3 {x=2.0f};
            dimorphos.scaledBody.transform.position = new Vector3 {x=2.1f};
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, 0.2f, "Real transform distances restore after zooming away from every candidate");
            didymos.scaledBody.transform.position = new Vector3 {x=0.2f};
            dimorphos.scaledBody.transform.position = new Vector3 {x=0.3f};
            Camera.FirePreCull(mapCamera);

            MapView.MapIsEnabled = false;
            addon.Update();
            Near(mapCamera, 0.2f, "Switching to ordinary flight releases map camera");
            Camera.FirePreCull(localCamera);
            Near(flightScaled, 0.45f, "Local camera pre-cull cannot patch the scaled flight camera");
            Camera.FirePreCull(flightScaled);
            Near(flightScaled, moonNear, "Ordinary flight patches only ScaledCamera.Instance.cam");
            Check(flightScaled.farClipPlane == 88888888f, "Scaled flight far plane remains unchanged");
            Near(localCamera, 0.31f, "Ordinary flight leaves the local camera untouched");
            flightScaled.nearClipPlane = 0.6f;
            Camera.FirePreCull(flightScaled);
            Near(flightScaled, moonNear, "External larger near value is adopted then safely reduced");
            MapView.MapIsEnabled = true;
            addon.Update();
            Near(flightScaled, 0.6f, "Mode switch restores the latest external flight baseline");

            Camera.FirePreCull(mapCamera);
            ScaledCamera.Instance.cam = mapCamera;
            MapView.MapIsEnabled = false;
            addon.Update();
            Near(mapCamera, 0.2f, "Shared map/flight camera restores across mode switch");
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, moonNear, "Shared camera can immediately serve ordinary flight");
            mapCamera.nearClipPlane = 0.123f;
            MapView.MapIsEnabled = true;
            addon.Update();
            Near(mapCamera, 0.123f, "Mode change preserves another mod's later near-plane write");
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, moonNear, "Map resumes using the external value as baseline");
            HighLogic.LoadedScene = GameScenes.SPACECENTER;
            addon.Update();
            Near(mapCamera, 0.123f, "Leaving flight restores the external baseline");

            HighLogic.LoadedScene = GameScenes.FLIGHT;
            MapView.MapIsEnabled = false;
            Camera.FirePreCull(mapCamera);
            Near(mapCamera, moonNear, "Ordinary flight reactivates after scene eligibility returns");
            ScaledCamera.Instance.isActiveAndEnabled = false;
            addon.Update();
            Near(mapCamera, 0.123f, "Disabled ScaledCamera component restores the camera");
            ScaledCamera.Instance.isActiveAndEnabled = true;
            Camera.FirePreCull(mapCamera);
            mapCamera.isActiveAndEnabled = false;
            addon.Update();
            Near(mapCamera, 0.123f, "Disabled Unity Camera restores even without a render callback");
            mapCamera.isActiveAndEnabled = true;
            Camera.FirePreCull(mapCamera);
            addon.OnDestroy();
            Near(mapCamera, 0.123f, "Destroy releases the final ordinary-flight adjustment");
            Check(Camera.SubscriberCount == 0 && GameEvents.onGameSceneLoadRequested.SubscriberCount == 0
                && GameEvents.onLevelWasLoaded.SubscriberCount == 0, "Destroy removes all camera/scene subscriptions");
            return checks;
        }
        finally
        {
            addon.OnDestroy();
            FlightGlobals.Bodies.Clear();
            PlanetariumCamera.fetch = null;
            PlanetariumCamera.Camera = null;
            ScaledCamera.Instance = null;
            ScaledSpace.InverseScaleFactor = originalScale;
            MapView.MapIsEnabled = false;
            HighLogic.LoadedScene = GameScenes.MAINMENU;
        }
    }
}
