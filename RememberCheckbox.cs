using GUIFramework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RememberPassword
{
    internal sealed class RememberCheckbox
    {
        private Sprite boxSprite;
        private Sprite markSprite;
        private Image.Type boxType;
        private Image.Type markType;
        private ColorBlock colors = ColorBlock.defaultColorBlock;

        internal void CaptureStyle(Toggle nativeToggle)
        {
            if (!nativeToggle)
                return;

            colors = nativeToggle.colors;
            if (nativeToggle.targetGraphic is Image box)
            {
                boxSprite = box.sprite;
                boxType = box.type;
            }

            if (nativeToggle.graphic is Image mark)
            {
                markSprite = mark.sprite;
                markType = mark.type;
            }
        }

        internal Toggle Create(GuiInputField input, string caption)
        {
            RectTransform row = AddRect("RememberPassword", input.transform);
            row.anchorMin = Vector2.zero;
            row.anchorMax = Vector2.right;
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -8f);
            row.sizeDelta = new Vector2(0f, 32f);
            row.gameObject.AddComponent<Image>().color = Color.clear;

            RectTransform box = AddRect("Background", row);
            box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
            box.pivot = new Vector2(0f, 0.5f);
            box.sizeDelta = new Vector2(22f, 22f);
            Image background = box.gameObject.AddComponent<Image>();
            background.sprite = boxSprite;
            background.type = boxType;
            background.color = boxSprite ? Color.white : new Color(0.22f, 0.18f, 0.13f);
            background.raycastTarget = false;

            RectTransform mark = AddRect("Checkmark", box);
            mark.anchorMin = Vector2.zero;
            mark.anchorMax = Vector2.one;
            mark.sizeDelta = markSprite ? Vector2.zero : new Vector2(-8f, -8f);
            Image checkmark = mark.gameObject.AddComponent<Image>();
            checkmark.sprite = markSprite;
            checkmark.type = markType;
            checkmark.color = markSprite ? Color.white : new Color(0.96f, 0.76f, 0.40f);
            checkmark.raycastTarget = false;

            RectTransform label = AddRect("Label", row);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(32f, 0f);
            label.offsetMax = Vector2.zero;
            TextMeshProUGUI text = label.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = input.textComponent.font;
            text.fontSharedMaterial = input.textComponent.fontSharedMaterial;
            text.color = input.textComponent.color;
            text.fontSize = Mathf.Min(input.textComponent.fontSize, 24f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            text.text = caption;

            Toggle toggle = row.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = checkmark;
            toggle.colors = colors;
            toggle.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = input };
            return toggle;
        }

        private static RectTransform AddRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
