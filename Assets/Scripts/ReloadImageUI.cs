using UnityEngine;
using UnityEngine.UI;

// While the gun reloads: shows the reload icon and fills a bar under it over the reload time.
// Put this on an object that stays active; it shows and hides the Content child.
public class ReloadImageUI : MonoBehaviour
{
    [SerializeField] private Spaceman player;
    [Tooltip("Child holding the icon and the bar. Hidden when not reloading.")]
    [SerializeField] private GameObject content;
    [Tooltip("Image with Image Type = Filled, Horizontal, like HealthBarFill.")]
    [SerializeField] private Image progressFill;

    private bool wasReloading;
    private float reloadStart;
    private float reloadDuration;

    private void Start()
    {
        if (player == null) player = FindAnyObjectByType<Spaceman>();
        if (content != null) content.SetActive(false);
    }

    private void Update()
    {
        if (player == null) return;
        bool reloading = player.IsReloading;

        // Just started: remember how long this reload takes.
        // Guns can't be switched mid-reload, so the time can't change underneath us.
        if (reloading && !wasReloading)
        {
            reloadStart = Time.time;
            reloadDuration = Mathf.Max(0.01f, player.prime_wpn_reloadTime);
            if (content != null) content.SetActive(true);
        }
        else if (!reloading && wasReloading)
        {
            if (content != null) content.SetActive(false);
        }
        wasReloading = reloading;

        if (reloading && progressFill != null)
            progressFill.fillAmount = Mathf.Clamp01((Time.time - reloadStart) / reloadDuration);
    }
}
