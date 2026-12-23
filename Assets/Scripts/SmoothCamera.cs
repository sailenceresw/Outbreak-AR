using System;
using System.Collections;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// The room is seen through the phone's camera, and ARCore starts that at 30 pictures a second while the game
// draws 60: turn quickly and the room judders behind smooth zombies. Where the phone offers the same picture at
// 60, this asks for it. It has a switch in the settings: 60 costs battery and lets in less light.
public class SmoothCamera : MonoBehaviour
{
    const float GiveUpAfter = 10f, MeasureSeconds = 5f;

    ARCameraManager cameraManager;
    int pictures;

    public static void Attach(Camera camera)
    {
        ARCameraManager manager = camera != null ? camera.GetComponent<ARCameraManager>() : null;
        if (manager == null) return;
        SmoothCamera smooth = camera.gameObject.AddComponent<SmoothCamera>();
        smooth.cameraManager = manager;
        manager.frameReceived += smooth.OnFrame;
        smooth.StartCoroutine(smooth.Run());
    }

    void OnDestroy()
    {
        if (cameraManager != null) cameraManager.frameReceived -= OnFrame;
    }

    void OnFrame(ARCameraFrameEventArgs args)
    {
        pictures++;
    }

    IEnumerator Run()
    {
        // a phone that had to be drawn lighter has nothing to spare for this
        if (GameSettings.SmoothCamera && GameSettings.Lighter == 0)
        {
            // the list is empty until the camera is up; changing it early costs none of the room scan
            float giveUp = Time.unscaledTime + GiveUpAfter;
            while (!TryRaise() && Time.unscaledTime < giveUp) yield return null;
        }

        // what the phone really delivers, for the log
        yield return new WaitForSecondsRealtime(2f);
        int from = pictures, drawnFrom = Time.frameCount;
        yield return new WaitForSecondsRealtime(MeasureSeconds);
        Debug.Log("SmoothCamera: camera " + ((pictures - from) / MeasureSeconds).ToString("0") + " fps, game "
            + ((Time.frameCount - drawnFrom) / MeasureSeconds).ToString("0") + " fps");
    }

    // false while there's nothing to choose from yet
    bool TryRaise()
    {
        try
        {
            XRCameraConfiguration? now = cameraManager.currentConfiguration;
            if (!now.HasValue) return false;
            using (NativeArray<XRCameraConfiguration> offered = cameraManager.GetConfigurations(Allocator.Temp))
            {
                if (!offered.IsCreated || offered.Length == 0) return false;
                foreach (XRCameraConfiguration other in offered)
                {
                    // the same picture and depth, only more often
                    if (other.resolution != now.Value.resolution || other.depthSensorSupported != now.Value.depthSensorSupported) continue;
                    if ((other.framerate ?? 0) < 60 || (now.Value.framerate ?? 0) >= 60) continue;
                    cameraManager.currentConfiguration = other;
                    break;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("SmoothCamera: staying at the camera's own rate: " + e.Message);
        }
        return true;
    }
}
