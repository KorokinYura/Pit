using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Pit.DevTools
{
    /// <summary>
    /// The debug panel's scope in the DevTools scene, a child of the main scene's PitLifetimeScope (its parent
    /// reference), which provides the world, the command senders and the presentation.
    /// </summary>
    public sealed class DevToolsLifetimeScope : LifetimeScope
    {
        [SerializeField]
        private UIDocument _document = null!;
        [SerializeField]
        private DevToolsConfig _config = null!;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_document == null || _config == null)
            {
                throw new InvalidOperationException("DevToolsLifetimeScope needs its UI document and dev tools config set in DevTools.unity.");
            }

            new DevToolsInstaller(_document, _config).Install(builder);
        }
    }
}
