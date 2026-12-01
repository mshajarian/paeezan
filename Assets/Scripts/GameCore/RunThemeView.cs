using Progression;
using ScriptableObjects.Services;
using UnityEngine;

namespace GameCore
{
    [DisallowMultipleComponent]
    public sealed class RunThemeView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer ballRenderer;
        [SerializeField] private SpriteRenderer ringRenderer;
        [SerializeField] private Camera gameCamera;

        private void Awake()
        {
            var catalog = ShopCatalog.Main;
            var progression = PlayerPrefsSaveService.Progression;
            var playerTheme = catalog.ResolveTheme(progression, ThemeCategory.Player);
            var worldTheme = catalog.ResolveTheme(progression, ThemeCategory.World);

            // BallController.Start captures this color for the death animation and retry.
            if (ballRenderer && !playerTheme.IsDefault)
                ballRenderer.color = playerTheme.Tint;

            if (worldTheme.IsDefault)
                return;

            if (ringRenderer)
                ringRenderer.color = worldTheme.Tint;
            if (gameCamera)
                gameCamera.backgroundColor = worldTheme.BackgroundTint;
        }
    }
}
