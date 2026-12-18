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
