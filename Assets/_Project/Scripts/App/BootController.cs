using Lanefront.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.App
{
    /// <summary>Application entry bootstrapper that configures display settings and opens MainMenu.</summary>
    public sealed class BootController : MonoBehaviour
    {
        const string Tag = "App.Boot";

        // ASSUMPTION: M0 Boot configures landscape orientation and 60 FPS target before loading MainMenu.
        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Application.targetFrameRate = 60;
        }

        void Start()
        {
            Log.Info(Tag, "Boot complete. Loading MainMenu.");
            SceneManager.LoadScene(AppScenes.MainMenu);
        }
    }
}
