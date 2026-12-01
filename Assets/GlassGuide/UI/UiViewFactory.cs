using UnityEngine;

namespace GlassGuide.UI
{
    public static class UiViewFactory
    {
        public static IGlassGuideView Create(
            Transform parent,
            UiDeviceMode mode,
            Camera worldCamera = null,
            bool glassesLayout = false)
        {
            IGlassGuideView view = mode == UiDeviceMode.Glasses
                ? GlassesUiView.Create(parent, worldCamera)
                : PhoneUiView.Create(parent, glassesLayout);
            view.Initialize(mode);
            return view;
        }
    }
}
