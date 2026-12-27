using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Pit.DevTools
{
    /// <summary>
    /// The dev tools' scope in the DevTools scene, a child of the main scene's PitLifetimeScope (its parent reference),
    /// which provides the world, the command senders, the presentation and the UI.
    /// </summary>
    public sealed class DevToolsLifetimeScope : LifetimeScope
    {
        [SerializeField]
        private DevToolsConfig _config = null!;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_config == null || _config.DebugWindowPrefab == null || _config.VersionPrefab == null)
            {
                throw new InvalidOperationException("DevToolsLifetimeScope needs its dev tools config set in DevTools.unity, with the prefabs of the Debug window and the version.");
            }

            new DevToolsInstaller(_config).Install(builder);
        }
    }
}
