#nullable enable
using System;
using UnityEngine;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Angular-inspired reusable UI component base class for Unity uGUI.
    /// Components encapsulate their own visual subtree (<see cref="Root"/>), mount cleanly into any parent,
    /// and support in-place reactive updates via <see cref="UiComponent{TProps}.Bind"/> without destroying the tree.
    /// </summary>
    public abstract class UiComponent : IDisposable
    {
        public RectTransform Root { get; private set; } = null!;
        public bool IsMounted => Root != null;

        public RectTransform Mount(Transform parent)
        {
            if (IsMounted)
            {
                throw new InvalidOperationException($"{GetType().Name} is already mounted.");
            }

            Root = CreateRoot(parent);
            OnMount(Root);
            return Root;
        }

        public void SetVisible(bool visible)
        {
            if (Root != null && Root.gameObject.activeSelf != visible)
            {
                Root.gameObject.SetActive(visible);
            }
        }

        public virtual void Dispose()
        {
            if (Root != null)
            {
                UnityEngine.Object.Destroy(Root.gameObject);
                Root = null!;
            }
        }

        protected virtual RectTransform CreateRoot(Transform parent) =>
            MaterialLayout.CreateChild(parent, GetType().Name);

        protected abstract void OnMount(RectTransform root);
    }

    /// <summary>
    /// Typed stateful UI component supporting repeated in-place <see cref="Bind"/> calls
    /// (analogous to Angular <c>@Input()</c> updates + change detection).
    /// </summary>
    public abstract class UiComponent<TProps> : UiComponent
    {
        public TProps? CurrentProps { get; private set; }

        public void Bind(TProps props)
        {
            if (!IsMounted)
            {
                throw new InvalidOperationException($"Cannot Bind {GetType().Name} before calling Mount(parent).");
            }

            CurrentProps = props;
            OnBind(props);
        }

        protected abstract void OnBind(TProps props);
    }
}
