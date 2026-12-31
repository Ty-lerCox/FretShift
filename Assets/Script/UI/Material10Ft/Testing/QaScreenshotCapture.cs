#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Dev-only screenshot capture helper for automated E2E &amp; UI visual QA runners.
    /// Uses <see cref="ScreenCapture.CaptureScreenshotAsTexture"/> when the desktop DWM swapchain is active,
    /// and transparently falls back to a 2-pass offscreen 1920x1080 URP Scene + Standalone Base UI Camera
    /// composite when Windows blanks the monitor or runs behind a locked desktop swapchain.
    /// </summary>
    public static class QaScreenshotCapture
    {
        public static void CaptureToPng(string fullPath, int width = 1920, int height = 1080)
        {
            Texture2D? swapTex = null;
            try
            {
                swapTex = ScreenCapture.CaptureScreenshotAsTexture();
                if (swapTex != null && swapTex.width == width && swapTex.height == height && !IsAllBlack(swapTex))
                {
                    File.WriteAllBytes(fullPath, swapTex.EncodeToPNG());
                    return;
                }
            }
            catch
            {
                // Fall through to offscreen URP composite
            }
            finally
            {
                if (swapTex != null)
                {
                    UnityEngine.Object.Destroy(swapTex);
                }
            }

            CaptureOffscreenUrpComposite(fullPath, width, height);
        }

        private static bool IsAllBlack(Texture2D tex)
        {
            int w = tex.width;
            int h = tex.height;
            if (w < 8 || h < 8)
            {
                return true;
            }

            for (int gy = 1; gy <= 7; gy++)
            {
                int py = (h * gy) / 8;
                for (int gx = 1; gx <= 7; gx++)
                {
                    int px = (w * gx) / 8;
                    Color32 c = tex.GetPixel(px, py);
                    if (c.r > 3 || c.g > 3 || c.b > 3)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void CaptureOffscreenUrpComposite(string fullPath, int width, int height)
        {
            var rtDesc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
            {
                sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear,
                msaaSamples = 1,
            };

            var finalRt = new RenderTexture(rtDesc);
            finalRt.Create();

            RenderTexture? sceneRt = null;
            GameObject? backdropGo = null;

            var uiCamGo = new GameObject("__QaOffscreenUiCamera");
            uiCamGo.transform.position = new Vector3(50000f, 50000f, 0f);
            uiCamGo.transform.rotation = Quaternion.identity;
            var uiCam = uiCamGo.AddComponent<Camera>();
            uiCam.orthographic = true;
            uiCam.orthographicSize = 5.4f;
            uiCam.nearClipPlane = 0.1f;
            uiCam.farClipPlane = 500f;
            uiCam.cullingMask = ~0;
            uiCam.allowHDR = false;
            uiCam.allowMSAA = false;
            uiCam.clearFlags = CameraClearFlags.SolidColor;
            uiCam.backgroundColor = new Color(0.05f, 0.055f, 0.075f, 1f);
            uiCam.enabled = false;
            var uiCamData = uiCam.GetUniversalAdditionalCameraData();
            uiCamData.renderType = CameraRenderType.Base;
            uiCamData.renderPostProcessing = false;

            // Bind targetTexture FIRST so uiCam.pixelWidth/pixelHeight equal 1920x1080 before CanvasScaler runs
            uiCam.targetTexture = finalRt;

            // Find active URP Base scene camera(s) without an existing RenderTexture target
            var baseCameras = Camera.allCameras
                .Where(c => c != null && c != uiCam && c.enabled && c.gameObject.activeInHierarchy && c.targetTexture == null)
                .Where(c => c.GetUniversalAdditionalCameraData().renderType == CameraRenderType.Base)
                .OrderBy(c => c.depth)
                .ToList();

            // Collect active ScreenSpaceOverlay root canvases sorted by sortingOrder
            var overlayCanvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c != null && c.isRootCanvas && c.enabled && c.gameObject.activeInHierarchy && c.renderMode == RenderMode.ScreenSpaceOverlay)
                .OrderBy(c => c.sortingOrder)
                .ToList();

            var savedCanvasStates = new List<(Canvas Canvas, Camera? WorldCam, float PlaneDist)>(overlayCanvases.Count);

            var prevActive = RenderTexture.active;
            try
            {
                // Pass 0: Refresh any active RenderTexture-backed cameras (e.g. HighwayCameraRendering.HighwaysOutputTexture)
                foreach (var rtCam in Camera.allCameras.Where(c => c != null && c != uiCam && c.enabled && c.gameObject.activeInHierarchy && c.targetTexture != null))
                {
                    rtCam.Render();
                }

                // Pass 1: Render 3D scene Base camera(s) cleanly into sceneRt without mutating URP cameraStack
                if (baseCameras.Count > 0)
                {
                    sceneRt = new RenderTexture(rtDesc);
                    sceneRt.Create();

                    foreach (var cam in baseCameras)
                    {
                        var prevTarget = cam.targetTexture;
                        try
                        {
                            cam.targetTexture = sceneRt;
                            cam.Render();
                        }
                        finally
                        {
                            cam.targetTexture = prevTarget;
                        }
                    }

                    backdropGo = new GameObject("__QaSceneBackdropCanvas", typeof(RectTransform));
                    backdropGo.layer = 5;
                    var backdropCanvas = backdropGo.AddComponent<Canvas>();
                    backdropCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    backdropCanvas.worldCamera = uiCam;
                    backdropCanvas.planeDistance = 450f;
                    backdropCanvas.overrideSorting = true;
                    backdropCanvas.sortingOrder = -30000;

                    var imgGo = new GameObject("SceneRawImage", typeof(RectTransform));
                    imgGo.layer = 5;
                    var imgRt = (RectTransform) imgGo.transform;
                    imgRt.SetParent(backdropGo.transform, false);
                    imgRt.anchorMin = Vector2.zero;
                    imgRt.anchorMax = Vector2.one;
                    imgRt.offsetMin = Vector2.zero;
                    imgRt.offsetMax = Vector2.zero;
                    imgRt.localScale = Vector3.one;
                    var rawImg = imgGo.AddComponent<RawImage>();
                    rawImg.texture = sceneRt;
                    rawImg.color = Color.white;
                    rawImg.raycastTarget = false;
                }

                // Pass 2: Route all active ScreenSpaceOverlay root canvases through standalone 1920x1080 uiCam
                for (int i = 0; i < overlayCanvases.Count; i++)
                {
                    var c = overlayCanvases[i];
                    savedCanvasStates.Add((c, c.worldCamera, c.planeDistance));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = uiCam;
                    c.planeDistance = Mathf.Max(2f, 380f - (i * 3f));

                    if (c.TryGetComponent<CanvasScaler>(out var scaler) && scaler.enabled)
                    {
                        scaler.enabled = false;
                        scaler.enabled = true;
                    }
                }

                Canvas.ForceUpdateCanvases();
                uiCam.Render();

                RenderTexture.active = finalRt;
                var outTex = new Texture2D(width, height, TextureFormat.RGB24, mipChain: false);
                try
                {
                    outTex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    outTex.Apply();
                    File.WriteAllBytes(fullPath, outTex.EncodeToPNG());
                }
                finally
                {
                    UnityEngine.Object.Destroy(outTex);
                }
            }
            finally
            {
                RenderTexture.active = prevActive;
                uiCam.targetTexture = null;

                foreach (var (c, worldCam, planeDist) in savedCanvasStates)
                {
                    if (c != null)
                    {
                        c.renderMode = RenderMode.ScreenSpaceOverlay;
                        c.worldCamera = worldCam;
                        c.planeDistance = planeDist;

                        if (c.TryGetComponent<CanvasScaler>(out var scaler) && scaler.enabled)
                        {
                            scaler.enabled = false;
                            scaler.enabled = true;
                        }
                    }
                }

                Canvas.ForceUpdateCanvases();

                if (backdropGo != null)
                {
                    UnityEngine.Object.Destroy(backdropGo);
                }

                UnityEngine.Object.Destroy(uiCamGo);

                if (sceneRt != null)
                {
                    sceneRt.Release();
                    UnityEngine.Object.Destroy(sceneRt);
                }

                finalRt.Release();
                UnityEngine.Object.Destroy(finalRt);
            }
        }
    }
}
#endif
