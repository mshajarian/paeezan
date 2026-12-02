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
            ApplyThemes(ShopCatalog.Main, PlayerPrefsSaveService.Progression);
        }

        private void ApplyThemes(ShopCatalog catalog, ProgressionService progression)
        {
            var playerTheme = catalog.ResolveTheme(progression, ThemeCategory.Player);
            var worldTheme = catalog.ResolveTheme(progression, ThemeCategory.World);

            // BallController.Start captures this color for the death animation and retry.
            if (ballRenderer && !playerTheme.IsDefault)
            {
                ballRenderer.sprite = playerTheme.Icon;
                ballRenderer.color = playerTheme.Tint;
            }

            if (worldTheme.IsDefault)
                return;

            if (ringRenderer)
            {
                ringRenderer.sprite = worldTheme.Icon;
                ringRenderer.color = worldTheme.Tint;
            }
            if (gameCamera)
                gameCamera.backgroundColor = worldTheme.BackgroundTint;
        }
    }
}
