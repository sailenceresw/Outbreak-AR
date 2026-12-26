using System;
using System.Collections;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.Scripting;

// the game never names this assembly, so the build has to be told to keep it
[assembly: AlwaysLinkAssembly]

// Runs the game's own model (Resources/Spotter, made by Tools~/Spotter) on the phone's processor, a few layers a
// frame, so a look never costs a frame its smoothness. Compiled only when com.unity.ai.inference is installed.
[Preserve]
public class PhoneSpotter : MonoBehaviour, ISpotter
{
    const int LayersPerFrame = 14;

    Worker worker;
    Tensor<float> picture;
    float[] values;
    bool broken;

    public int Width { get; private set; }
    public int Height { get; private set; }
    public bool Busy { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SignIn()
    {
        GameObject holder = new GameObject("PhoneSpotter");
        DontDestroyOnLoad(holder);
        KitServices.Spotter = holder.AddComponent<PhoneSpotter>();
    }

    // loaded when the first room is scanned, not while the game opens
    public bool GetReady()
    {
        if (worker != null) return true;
        if (broken) return false;
        ModelAsset asset = Resources.Load<ModelAsset>("Spotter/Spotter");
        if (asset == null)
        {
            broken = true;
            UnityEngine.Debug.LogWarning("PhoneSpotter: Resources/Spotter/Spotter is missing, so real things won't be recognised");
            return false;
        }
        Model model = ModelLoader.Load(asset);
        TensorShape shape = model.inputs[0].shape.ToTensorShape();
        Height = shape[2];
        Width = shape[3];
        values = new float[shape.length];
        picture = new Tensor<float>(shape);
        // small models run as fast here as on the graphics chip, which has the zombies to draw
        worker = new Worker(model, BackendType.CPU);
        return true;
    }

    public void Look(byte[] rgb, Action<float[], float[]> done)
    {
        if (Busy || !GetReady() || rgb.Length < Width * Height * 3) return;
        Busy = true;
        StartCoroutine(Looking(rgb, done));
    }

    IEnumerator Looking(byte[] rgb, Action<float[], float[]> done)
    {
        // rows of red, green, blue to three whole pictures, one for each
        int size = Width * Height;
        for (int i = 0; i < size; i++)
        {
            values[i] = rgb[i * 3] / 255f;
            values[size + i] = rgb[(i * 3) + 1] / 255f;
            values[(size * 2) + i] = rgb[(i * 3) + 2] / 255f;
        }
        picture.Upload(values);
        yield return null;

        IEnumerator layers = worker.ScheduleIterable(picture);
        for (int layer = 1; layers.MoveNext(); layer++) if (layer % LayersPerFrame == 0) yield return null;

        Tensor<float> boxes = worker.PeekOutput("boxes") as Tensor<float>, scores = worker.PeekOutput("scores") as Tensor<float>;
        boxes.ReadbackRequest();
        scores.ReadbackRequest();
        while (!boxes.IsReadbackRequestDone() || !scores.IsReadbackRequestDone()) yield return null;
        float[] places = boxes.DownloadToArray(), sure = scores.DownloadToArray();
        Busy = false;
        done?.Invoke(places, sure);
    }

    void OnDestroy()
    {
        worker?.Dispose();
        picture?.Dispose();
    }
}
