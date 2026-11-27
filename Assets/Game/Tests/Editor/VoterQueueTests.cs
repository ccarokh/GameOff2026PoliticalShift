using NUnit.Framework;
using PoliticalShift.Voters;

public class VoterQueueTests
{
    private static readonly object A = new(), B = new(), C = new(), D = new();

    private static VoterQueue<object> Queue(int capacity, params object[] members)
    {
        var queue = new VoterQueue<object>(capacity);
        foreach (object member in members)
        {
            queue.Enqueue(member);
        }

        return queue;
    }

    [Test]
    public void Enqueue_LinesUpAtTheBack()
    {
        var queue = new VoterQueue<object>(3);

        Assert.AreEqual(0, queue.Enqueue(A));
        Assert.AreEqual(1, queue.Enqueue(B));
        Assert.AreEqual(2, queue.Enqueue(C));
        Assert.AreSame(A, queue.Front);
        Assert.AreEqual(2, queue.IndexOf(C));
    }

    [Test]
    public void Full_TakesNobodyMore()
    {
        VoterQueue<object> queue = Queue(2, A, B);

        Assert.IsTrue(queue.IsFull);
        Assert.AreEqual(-1, queue.Enqueue(C));
        Assert.AreEqual(2, queue.Count);
    }

    [Test]
    public void Enqueue_SameMemberTwiceOrNull_IsRefused()
    {
        VoterQueue<object> queue = Queue(3, A);

        Assert.AreEqual(-1, queue.Enqueue(A));
        Assert.AreEqual(-1, queue.Enqueue(null));
        Assert.AreEqual(1, queue.Count);
    }

    [Test]
    public void Dequeue_FirstComeFirstServed_RestMovesUp()
    {
        VoterQueue<object> queue = Queue(3, A, B, C);

        Assert.AreSame(A, queue.Dequeue());

        Assert.AreSame(B, queue[0]);
        Assert.AreSame(C, queue[1]);
        Assert.IsFalse(queue.IsFull);
    }

    [Test]
    public void LeavingFromTheMiddle_ClosesTheGap()
    {
        VoterQueue<object> queue = Queue(4, A, B, C, D);

        Assert.IsTrue(queue.Remove(B));

        Assert.AreEqual(3, queue.Count);
        Assert.AreSame(A, queue[0]);
        Assert.AreSame(C, queue[1]);
        Assert.AreSame(D, queue[2]);
        Assert.AreEqual(-1, queue.IndexOf(B));
    }

    [Test]
    public void Remove_SomebodyNotInTheQueue_ChangesNothing()
    {
        VoterQueue<object> queue = Queue(3, A, B);

        Assert.IsFalse(queue.Remove(C));
        Assert.AreEqual(2, queue.Count);
    }

    [Test]
    public void EmptyQueue_HasNoFront()
    {
        var queue = new VoterQueue<object>(3);

        Assert.IsTrue(queue.IsEmpty);
        Assert.IsNull(queue.Front);
        Assert.IsNull(queue.Dequeue());
    }

    [Test]
    public void ZeroPlaces_IsAlwaysFull()
    {
        var queue = new VoterQueue<object>(0);

        Assert.IsTrue(queue.IsFull);
        Assert.AreEqual(-1, queue.Enqueue(A));
        Assert.AreEqual(0, new VoterQueue<object>(-3).Capacity);
    }

    [Test]
    public void RemoveAll_DropsMatchingMembers()
    {
        VoterQueue<object> queue = Queue(4, A, B, C);

        Assert.AreEqual(2, queue.RemoveAll(member => member != B));
        Assert.AreSame(B, queue.Front);
    }
}
