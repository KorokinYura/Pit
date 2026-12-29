using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>The drawn mark of one passage, its tip on the passage's place. Plain data: <see cref="PassageMarks"/> makes and places it.</summary>
    public sealed class PassageMark : IView
    {
        public PassageMark(GameObject root, SpriteRenderer renderer)
        {
            Root = root;
            Renderer = renderer;
        }

        public GameObject Root { get; }

        public SpriteRenderer Renderer { get; }
    }
}
