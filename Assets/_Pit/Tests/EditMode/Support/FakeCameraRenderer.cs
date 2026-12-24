using System;
using Pit.Presentation.Map;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>Gives an empty picture and counts them, or fails as a broken pipeline would.</summary>
    public sealed class FakeCameraRenderer : ICameraRenderer
    {
        public const string Failure = "the picture failed";

        public bool Fails { get; set; }

        public int Drawn { get; private set; }

        public RenderTexture? Draw(Camera camera)
        {
            Drawn++;
            if (Fails)
            {
                throw new InvalidOperationException(Failure);
            }

            return RenderTexture.GetTemporary(4, 4);
        }
    }
}
