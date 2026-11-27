using System.Linq;
using Gibberish;
using NUnit.Framework;
using UnityEngine;

/**
 * #3563: a speaker costs nothing while it is silent - no audio sources until a letter is
 * heard, and only the playing ones switched on - and a speaker beyond MaxDistance from the
 * listener plays nothing at all, though its line still runs.
 */
public class GibberishSpeakerTests
{
    private GameObject m_OwnListener;
    private GameObject m_Speaker;
    private Vector3 m_Ear;

    [SetUp]
    public void SetUp()
    {
        AudioListener listener = Object.FindFirstObjectByType<AudioListener>();
        if (listener == null)
        {
            m_OwnListener = new GameObject("Listener", typeof(AudioListener));
            listener = m_OwnListener.GetComponent<AudioListener>();
        }

        m_Ear = listener.transform.position;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Speaker);
        if (m_OwnListener != null)
        {
            Object.DestroyImmediate(m_OwnListener);
        }
    }

    private GibberishSpeaker SpeakerAt(float distance)
    {
        m_Speaker = new GameObject("Speaker");
        m_Speaker.transform.position = m_Ear + Vector3.right * distance;
        return m_Speaker.AddComponent<GibberishSpeaker>();
    }

    [Test]
    public void Silent_HasNoAudioSources()
    {
        SpeakerAt(3f);
        Assert.AreEqual(0, m_Speaker.GetComponents<AudioSource>().Length);
    }

    [Test]
    public void InEarshot_ALetterPlaysOnASourceSwitchedOn()
    {
        GibberishSpeaker speaker = SpeakerAt(3f);
        Assert.IsTrue(speaker.Speak("hello"));
        AudioSource[] sources = m_Speaker.GetComponents<AudioSource>();
        Assert.Greater(sources.Length, 0, "made for the first letter that is heard");
        Assert.AreEqual(1, sources.Count(s => s.enabled), "only the source of the first letter is on");
    }

    [Test]
    public void OutOfEarshot_NoSound_ButTheLineRuns()
    {
        GibberishSpeaker speaker = SpeakerAt(3f);
        m_Speaker.transform.position = m_Ear + Vector3.right * (speaker.MaxDistance + 5f);
        Assert.IsTrue(speaker.Speak("hello"));
        Assert.IsTrue(speaker.IsSpeaking, "the line takes as long as ever");
        Assert.AreEqual(0, m_Speaker.GetComponents<AudioSource>().Length, "nothing to hear: no source");
    }
}
