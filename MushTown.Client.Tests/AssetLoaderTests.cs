namespace MushTown.Client.Tests;

// T-20261218142249: the loader's device-free half. Decode runs on its own; the upload bookkeeping (counts, batch,
// slots) is a function without a texture, so these need no graphics device.
[TestClass]
public class AssetLoaderTests
{
    // A 2x3 png.
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAADCAYAAAC56t6BAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAAQSURBVBhXY/jPwPCfASsAADDqAf/dEjQTAAAAAElFTkSuQmCC";

    // A folder with one good png and one file that is not a png.
    private static string Root()
    {
        string dir = Directory.CreateTempSubdirectory("mush-asset-").FullName;
        File.WriteAllBytes(Path.Combine(dir, "good.png"), Convert.FromBase64String(Png));
        File.WriteAllBytes(Path.Combine(dir, "broken.png"), [1, 2, 3]);
        return dir;
    }

    private static AssetLoader Loader(string root) => new(root, new TextureCache(null));

    [TestMethod]
    public void Decode_ReadsThePngSizeAndPixels()
    {
        string root = Root();
        try
        {
            var decoded = AssetLoader.Decode(root, "good.png");
            Assert.IsNull(decoded.Error);
            Assert.AreEqual("good.png", decoded.Image);
            Assert.AreEqual(2, decoded.Width);
            Assert.AreEqual(3, decoded.Height);
            Assert.AreEqual(2 * 3 * 4, decoded.Data.Length, "RGBA bytes");
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void Decode_ABrokenPngComesBackAsAnError()
    {
        string root = Root();
        try
        {
            var decoded = AssetLoader.Decode(root, "broken.png");
            Assert.IsNotNull(decoded.Error);
            Assert.AreEqual("broken.png", decoded.Image);
            Assert.AreEqual(0, decoded.Width);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void Upload_CountsTheImage_AndHoldsItsSlotUntilItFinishes()
    {
        string root = Root();
        var loader = Loader(root);
        try
        {
            Assert.AreEqual(AssetLoader.WorkerCount, loader.FreeSlots);
            loader.Submit("good.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == 1, 5000), "the worker decoded it");
            Assert.AreEqual(AssetLoader.WorkerCount - 1, loader.FreeSlots, "a decoded image holds its slot");
            loader.BeginFrame();
            Assert.IsTrue(loader.TryTakeUpload(out var item));
            Assert.AreEqual("good.png", item.Image);
            Assert.AreEqual(AssetLoader.WorkerCount - 1, loader.FreeSlots, "the slot is free only after the upload");
            loader.FinishUpload(item.Image);
            Assert.AreEqual(1, loader.TotalLoaded);
            Assert.AreEqual(1, loader.FrameUploadCount);
            Assert.AreEqual(AssetLoader.WorkerCount, loader.FreeSlots);
            Assert.IsFalse(loader.TryTakeUpload(out _), "nothing else is ready");
        }
        finally
        {
            loader.Stop();
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void Upload_ADecodeFailureGivesTheSlotBackAndThrows()
    {
        string root = Root();
        var loader = Loader(root);
        try
        {
            loader.Submit("broken.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == 1, 5000), "the worker finished the bad decode");
            Assert.AreEqual(AssetLoader.WorkerCount - 1, loader.FreeSlots);
            Assert.ThrowsException<InvalidDataException>(() => loader.TryTakeUpload(out _));
            Assert.AreEqual(AssetLoader.WorkerCount, loader.FreeSlots, "the failed decode gave its slot back");
            Assert.AreEqual(0, loader.TotalLoaded);
        }
        finally
        {
            loader.Stop();
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void Urge_MovesAnImageAheadOfTheEarlierBatch()
    {
        string root = Root();
        var loader = Loader(root);
        try
        {
            const int Earlier = 64;
            for (int i = 0; i < Earlier; i++)
            {
                File.Copy(Path.Combine(root, "good.png"), Path.Combine(root, $"earlier{i}.png"));
                loader.Submit($"earlier{i}.png");
            }
            loader.Urge("good.png");
            // A worker already decoding finishes first (at most one image per worker), but the urged image is taken
            // before the rest of the queue: it uploads well before the 64 earlier ones run out.
            int index = -1;
            for (int i = 0; i < AssetLoader.WorkerCount * 4 && index < 0; i++)
            {
                Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload > 0, 5000), "a decode finished");
                Assert.IsTrue(loader.TryTakeUpload(out var item));
                loader.FinishUpload(item.Image);
                if (item.Image == "good.png") index = i;
            }
            Assert.IsTrue(index >= 0, "the urged image uploaded before the earlier batch ran out");
            Assert.IsTrue(loader.PendingDecode > 0, "the earlier batch was still queued");
        }
        finally
        {
            // Drain first: a worker still reading a file would keep the folder from being deleted on Windows.
            while (loader.PendingDecode > 0 || loader.PendingUpload > 0 || loader.FreeSlots < AssetLoader.WorkerCount)
            {
                if (loader.TryTakeUpload(out var item)) loader.FinishUpload(item.Image);
                else Thread.Yield();
            }
            loader.Stop();
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void SubmitAndUrge_QueueAnImageOnlyOnce()
    {
        string root = Root();
        var loader = Loader(root);
        try
        {
            loader.Submit("good.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == 1, 5000), "the worker decoded it");
            Assert.IsTrue(loader.TryTakeUpload(out var item));
            loader.FinishUpload(item.Image);
            Assert.AreEqual(1, loader.TotalLoaded);

            // Every worker holds an image and every slot is full: nothing in the queue can move behind the asserts.
            for (int i = 0; i < 2 * AssetLoader.WorkerCount; i++) loader.Submit($"missing{i}.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == AssetLoader.WorkerCount && loader.PendingDecode == 0, 5000), "the workers are all busy");

            loader.Submit("good.png"); // uploaded already: no new request
            loader.Urge("good.png");
            Assert.AreEqual(0, loader.PendingDecode);
            loader.Submit("wanted.png"); // queued once, then only moved
            Assert.AreEqual(1, loader.PendingDecode);
            loader.Submit("wanted.png");
            loader.Urge("wanted.png");
            Assert.AreEqual(1, loader.PendingDecode);
            Assert.AreEqual(AssetLoader.WorkerCount, loader.PendingUpload);
        }
        finally
        {
            // The workers below wait for a slot before opening any file, so the folder can be deleted.
            loader.Stop();
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void WaitForDecode_ReturnsAfterAWorkerFinishes()
    {
        string root = Root();
        var loader = Loader(root);
        try
        {
            loader.Submit("good.png");
            Assert.IsTrue(Task.Run(loader.WaitForDecode).Wait(5000), "the finished decode woke the wait");
            Assert.AreEqual(1, loader.PendingUpload);
        }
        finally
        {
            loader.Stop();
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void Batch_CountsOnlyTheImagesNotUpYet_AndStartsOver()
    {
        string root = Root();
        var loader = Loader(root);
        try
        {
            loader.BeginBatch(["good.png", "already.png"], loaded: image => image == "already.png");
            Assert.AreEqual(1, loader.BatchTotal, "an image already up is not in the batch");
            Assert.AreEqual(0, loader.BatchDone);
            loader.Submit("good.png");
            Assert.IsTrue(SpinWait.SpinUntil(() => loader.PendingUpload == 1, 5000));
            Assert.IsTrue(loader.TryTakeUpload(out _));
            loader.FinishUpload("good.png");
            Assert.AreEqual(1, loader.BatchDone, "the upload landed in the batch");
            loader.BeginBatch(["good.png", "already.png"], loaded: image => image == "already.png");
            Assert.AreEqual(1, loader.BatchTotal);
            Assert.AreEqual(0, loader.BatchDone, "a new batch starts over");
        }
        finally
        {
            loader.Stop();
            Directory.Delete(root, true);
        }
    }
}
