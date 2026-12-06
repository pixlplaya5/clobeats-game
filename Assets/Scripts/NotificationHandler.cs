using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NotificationHandler : MonoBehaviour
{
    class NotificationDisplay
    {
        public GameObject gameObject;
        public RectTransform rectTransform;
        public TMPro.TextMeshProUGUI textMesh;
        public bool isTemplate;
        public bool isRemoving;
        public Coroutine movement;
    }

    static NotificationHandler _instance;
    readonly List<NotificationDisplay> _displays = new List<NotificationDisplay>();
    bool _templateInUse;

    public static NotificationHandler Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<NotificationHandler>();
                if (_instance == null)
                {
                    var go = new GameObject("_NotificationHandler");
                    #if UNITY_EDITOR
                    go.hideFlags = HideFlags.HideAndDontSave;
                    #endif
                    _instance = go.AddComponent<NotificationHandler>();
                }
            }
            return _instance;
        }
    }
    public float showingYPosition = -300f;
    public float showingXPosition = 472f;
    public float downHidingYPosition = -410f;
    public float rightHidingXPosition = 800f;
    public float showSpeed = 5f;
    public string currentNotifText = "";
    public TMPro.TextMeshProUGUI textMesh;
    public bool notifShowing = false;
    public enum RiseDirection
    {
        Up,
        Down,
        UpFromRight,
        DownToRight,
        DownToBottom
    }
    public void SetNotifText(string text)
    {
        currentNotifText = text;
        if (_displays.Count > 0)
        {
            _displays[_displays.Count - 1].textMesh.text = text;
        }
        else if (textMesh != null)
        {
            textMesh.text = text;
        }
    }
    // shows notification indefinitely until HideNotif is called.
    public void ShowNotif(string text)
    {
        SetNotifText(text);
        ShowNotif();
    }
    public void ShowNotif(RiseDirection direction = RiseDirection.Up)
    {
        ShowNotification(currentNotifText, direction);
    }

    NotificationDisplay ShowNotification(string text, RiseDirection direction)
    {
        SFXPlayer sFX = FindAnyObjectByType<SFXPlayer>();
        sFX.PlayClip("notify");
        currentNotifText = text;

        NotificationDisplay display = CreateDisplay();
        display.textMesh.text = text;

        Vector2 shownPosition = new Vector2(showingXPosition, showingYPosition);
        Vector2 bottomPosition = new Vector2(showingXPosition, downHidingYPosition);
        Vector2 rightPosition = new Vector2(rightHidingXPosition, downHidingYPosition);
        switch (direction)
        {
            case RiseDirection.Up:
                display.rectTransform.anchoredPosition = bottomPosition;
                break;
            case RiseDirection.UpFromRight:
                display.rectTransform.anchoredPosition = rightPosition;
                break;
            case RiseDirection.Down:
            case RiseDirection.DownToRight:
                display.rectTransform.anchoredPosition = shownPosition;
                break;
            case RiseDirection.DownToBottom:
                display.rectTransform.anchoredPosition = shownPosition;
                break;
            default:
                display.rectTransform.anchoredPosition = bottomPosition;
                break;
        }

        _displays.Add(display);
        notifShowing = true;
        RepositionDisplays();
        return display;
    }

    public void HideNotif(RiseDirection direction = RiseDirection.Down)
    {
        if (_displays.Count > 0)
        {
            StartCoroutine(RemoveNotification(_displays[_displays.Count - 1], direction));
        }
    }
    public void ShowDefaultNotifWithTimeout(string text, float timeout, RiseDirection direction = RiseDirection.Up)
    {
        StartCoroutine(ShowNotifImmediatelyWithTimeout(text, timeout, direction));
    }
    public IEnumerator ShowNotifImmediatelyWithTimeout(string text, float timeout, RiseDirection direction = RiseDirection.Up)
    {
        NotificationDisplay display = ShowNotification(text, direction);
        float elapsed = 0f;
        while (elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        yield return RemoveNotification(display, RiseDirection.Down);
    }

    NotificationDisplay CreateDisplay()
    {
        NotificationDisplay display;
        if (!_templateInUse)
        {
            _templateInUse = true;
            display = new NotificationDisplay
            {
                gameObject = gameObject,
                rectTransform = GetComponent<RectTransform>(),
                textMesh = textMesh,
                isTemplate = true
            };
        }
        else
        {
            GameObject clone = Instantiate(gameObject, transform.parent);
            NotificationHandler cloneHandler = clone.GetComponent<NotificationHandler>();
            cloneHandler.enabled = false;
            display = new NotificationDisplay
            {
                gameObject = clone,
                rectTransform = clone.GetComponent<RectTransform>(),
                textMesh = cloneHandler.textMesh
            };
        }

        return display;
    }

    float GetStackSpacing(NotificationDisplay display)
    {
        return Mathf.Max(
            Mathf.Abs(downHidingYPosition - showingYPosition),
            display.rectTransform.rect.height);
    }

    void RepositionDisplays()
    {
        for (int i = 0; i < _displays.Count; i++)
        {
            NotificationDisplay display = _displays[i];
            float offset = 0f;
            for (int j = i + 1; j < _displays.Count; j++)
            {
                offset += GetStackSpacing(_displays[j]);
            }

            AnimateTo(display, new Vector2(showingXPosition, showingYPosition + offset));
        }
    }

    void AnimateTo(NotificationDisplay display, Vector2 targetPosition)
    {
        if (display.movement != null)
        {
            StopCoroutine(display.movement);
        }
        display.movement = StartCoroutine(AnimatePosition(display, targetPosition));
    }

    IEnumerator AnimatePosition(NotificationDisplay display, Vector2 targetPosition)
    {
        Vector2 startPosition = display.rectTransform.anchoredPosition;
        float duration = showSpeed > 0f ? 1f / showSpeed : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            display.rectTransform.anchoredPosition = Vector2.Lerp(startPosition, targetPosition, progress);
            yield return null;
        }

        display.rectTransform.anchoredPosition = targetPosition;
        display.movement = null;
    }

    IEnumerator RemoveNotification(NotificationDisplay display, RiseDirection direction)
    {
        if (display.isRemoving)
        {
            yield break;
        }

        display.isRemoving = true;
        _displays.Remove(display);
        notifShowing = _displays.Count > 0;
        RepositionDisplays();

        if (display.movement != null)
        {
            StopCoroutine(display.movement);
            display.movement = null;
        }

        Vector2 startPosition = display.rectTransform.anchoredPosition;
        Vector2 targetPosition;
        switch (direction)
        {
            case RiseDirection.Down:
                targetPosition = new Vector2(startPosition.x, downHidingYPosition);
                break;
            case RiseDirection.DownToRight:
                targetPosition = new Vector2(rightHidingXPosition, downHidingYPosition);
                break;
            case RiseDirection.DownToBottom:
                targetPosition = new Vector2(showingXPosition, downHidingYPosition);
                break;
            case RiseDirection.Up:
                targetPosition = new Vector2(showingXPosition, showingYPosition);
                break;
            case RiseDirection.UpFromRight:
                targetPosition = new Vector2(showingXPosition, showingYPosition);
                break;
            default:
                targetPosition = new Vector2(startPosition.x, downHidingYPosition);
                break;
        }

        yield return AnimatePosition(display, targetPosition);
        if (display.isTemplate)
        {
            _templateInUse = false;
            display.rectTransform.anchoredPosition = new Vector2(showingXPosition, downHidingYPosition);
        }
        else
        {
            Destroy(display.gameObject);
        }
    }
    public IEnumerator RiseNotif(RiseDirection direction)
    {
        RectTransform rectTransform = GetComponent<RectTransform>();
        Vector2 shownPosition = new Vector2(showingXPosition, showingYPosition);
        Vector2 bottomPosition = new Vector2(showingXPosition, downHidingYPosition);
        Vector2 rightPosition = new Vector2(rightHidingXPosition, downHidingYPosition);
        Vector2 startPosition;
        Vector2 targetPosition;

        switch (direction)
        {
            case RiseDirection.Up:
                startPosition = bottomPosition;
                targetPosition = shownPosition;
                break;
            case RiseDirection.Down:
                startPosition = rectTransform.anchoredPosition;
                targetPosition = new Vector2(startPosition.x, downHidingYPosition);
                break;
            case RiseDirection.UpFromRight:
                startPosition = rightPosition;
                targetPosition = shownPosition;
                break;
            case RiseDirection.DownToRight:
                startPosition = rectTransform.anchoredPosition;
                targetPosition = rightPosition;
                break;
            case RiseDirection.DownToBottom:
                startPosition = shownPosition;
                targetPosition = bottomPosition;
                break;
            default:
                yield break;
        }

        rectTransform.anchoredPosition = startPosition;
        float duration = showSpeed > 0f ? 1f / showSpeed : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            rectTransform.anchoredPosition = Vector2.Lerp(startPosition, targetPosition, progress);
            yield return null;
        }

        rectTransform.anchoredPosition = targetPosition;
    }
}
