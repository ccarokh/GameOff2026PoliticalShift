namespace PoliticalShift.Characters
{
    /// <summary>
    /// Lets an update that runs every frame run only every Every-th frame (#3563), e.g. the face
    /// and the pose of a character far away that nobody sees. Characters with the same stride
    /// take their turns on different frames (their phase), so the work is spread evenly. The
    /// time of the skipped frames is not lost: the update that is due gets all of it.
    /// </summary>
    public struct FrameStride
    {
        private int m_Every;
        private int m_Phase;
        private float m_Pending;

        /// <param name="phase">Which of the frames is this one's turn (any number, e.g. the instance ID).</param>
        public FrameStride(int phase)
        {
            m_Every = 1;
            m_Phase = phase & 0x7fffffff;
            m_Pending = 0f;
        }

        /// <summary>Runs every this many frames; 1 (and less) = every frame.</summary>
        public int Every
        {
            get => m_Every < 1 ? 1 : m_Every;
            set => m_Every = value < 1 ? 1 : value;
        }

        /// <summary>
        /// Whether the update is due in frame <paramref name="frame"/>, which took
        /// <paramref name="frameDelta"/> seconds; <paramref name="deltaTime"/>: the seconds since
        /// it last ran (the skipped frames included), 0 when it is not due.
        /// </summary>
        public bool Due(int frame, float frameDelta, out float deltaTime)
        {
            m_Pending += frameDelta;
            int every = Every;
            if (every > 1 && ((frame & 0x7fffffff) + m_Phase % every) % every != 0)
            {
                deltaTime = 0f;
                return false;
            }

            deltaTime = m_Pending;
            m_Pending = 0f;
            return true;
        }
    }
}
