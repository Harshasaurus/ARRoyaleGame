using System.Collections.Generic;
using Lanefront.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.App
{
    /// <summary>Application entry bootstrapper initializing ServiceRegistry and injecting loaded scenes cleanly.</summary>
    public sealed class BootController : MonoBehaviour
    {
        const string Tag = "App.Boot";

        readonly List<GameObject> _rootObjectsScratch = new List<GameObject>(32);
        ServiceRegistry _services;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);

            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Application.targetFrameRate = 60;

            _services = new ServiceRegistry();
            _services.Register<IEventBus>(new EventBus());
            _services.Register<ISettingsService>(new PlayerPrefsSettingsService());
            _services.Register(new MatchLaunchOptions());

            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        void Start()
        {
            Log.Info(Tag, "Boot complete. Loading MainMenu.");
            SceneManager.LoadScene(AppScenes.MainMenu);
        }

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid())
            {
                return;
            }

            _rootObjectsScratch.Clear();
            scene.GetRootGameObjects(_rootObjectsScratch);

            for (int i = 0; i < _rootObjectsScratch.Count; i++)
            {
                MonoBehaviour[] components = _rootObjectsScratch[i].GetComponentsInChildren<MonoBehaviour>(true);
                for (int c = 0; c < components.Length; c++)
                {
                    if (components[c] is IServiceRegistryConsumer consumer)
                    {
                        consumer.InjectServices(_services);
                    }
                }
            }
        }
    }
}
