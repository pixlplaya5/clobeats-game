using UnityEngine;


public class GuitarPlayer : MonoBehaviour
{
    public void NoteHit(int laneIndex, int midiVelocity)
    {
        if (laneIndex == 5)
        {
            VenueAnimationPlayer.Instance.TryPlayAnimHighwayCam("OpenKick");
        }
        else if (laneIndex == 6)
        {
            VenueAnimationPlayer.Instance.TryPlayAnimHighwayCam("OpenKick");
        }
        else if (laneIndex == 7)
        {
            VenueAnimationPlayer.Instance.TryPlayAnimHighwayCam("OpenKick");
        }
        if (!GameManager.Instance.inFreestyle) return;
        SFXPlayer player = FindAnyObjectByType<SFXPlayer>();
        if (player != null)
        {
            //Shake(gameObject, 0.2f, 100);
            float volumeScale = Mathf.Round(midiVelocity / 127f * 100f) / 100f;
            if (GameManager.Instance.currentPart == "Drums")
            {
                if (laneIndex == 0)
                {
                    player.PlayClip("Snare", volumeScale);
                }
                else if (laneIndex == 1)
                {
                    player.PlayClip("Hihat", volumeScale);
                }
                else if (laneIndex == 2)
                {
                    player.PlayClip("HighTom", volumeScale);
                }
                else if (laneIndex == 3)
                {
                    player.PlayClip("Crash", volumeScale);
                }
                else if (laneIndex == 4)
                {
                    player.PlayClip("LowTom", volumeScale);
                }
                else if (laneIndex == 5)
                {
                    player.PlayClip("Kick", volumeScale);
                }
                else if (laneIndex == 6)
                {
                    player.PlayClip("Kick", volumeScale);
                }
                else if (laneIndex == 7)
                {
                    player.PlayClip("Kick", volumeScale);
                }
            }
            else
            {
                player.PlayClip("Tick", volumeScale);
            }
        }
    }
    public void SetOpacity(float amount)
    {
        float amounClamp = Mathf.Clamp01(amount);
        SpriteRenderer[] sprites = gameObject.GetComponentsInChildren<SpriteRenderer>();
        foreach (var sprt in sprites)
        {
            sprt.color = new Color(sprt.color.r, sprt.color.g, sprt.color.b, amounClamp);
        }
    }

    public System.Collections.IEnumerator Shake(GameObject objectToShake, float duration, float magnitude)
    {
        Vector3 originalPosition = objectToShake.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float z = Mathf.Lerp(0f, -0.2f, elapsed);

            objectToShake.transform.localPosition = originalPosition + new Vector3(0, 0, z); // Adjust Z if needed for 3D shake
            elapsed += Time.deltaTime;
            yield return null; // Wait for the next frame
        }

        objectToShake.transform.localPosition = originalPosition; // Reset to original position
    }
    
    

    
    
}
