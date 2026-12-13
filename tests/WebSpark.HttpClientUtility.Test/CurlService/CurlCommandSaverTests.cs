using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using WebSpark.HttpClientUtility.CurlService;

namespace WebSpark.HttpClientUtility.Test.CurlService
{
    [TestClass]
    public class CurlCommandSaverTests
    {
     private Mock<ILogger> _mockLogger = null!;
        private Mock<IConfiguration> _mockConfiguration = null!;
    private string _tempDirectory = null!;

        [TestInitialize]
        public void TestInitialize()
        {
  // Use Loose mocking to avoid strict verification issues
            _mockLogger = new Mock<ILogger>(MockBehavior.Loose);
       _mockConfiguration = new Mock<IConfiguration>(MockBehavior.Loose);

            // Create a temporary directory for testing
    _tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
         Directory.CreateDirectory(_tempDirectory);
        }

        [TestCleanup]
        public void TestCleanup()
        {
            // Clean up the temporary directory after tests
     if (Directory.Exists(_tempDirectory))
            {
   Directory.Delete(_tempDirectory, true);
            }
        }

        private CurlCommandSaver CreateCurlCommandSaver(bool configureValidFolder = true, bool useBatchProcessing = false)
        {
   if (configureValidFolder)
            {
       // Setup the base CsvOutputFolder configuration
    _mockConfiguration.Setup(x => x["CsvOutputFolder"]).Returns(_tempDirectory);
          _mockConfiguration.Setup(x => x["CsvFileName"]).Returns("curl_commands");

    // Setup the configuration section approach for other settings
       var mockSection = new Mock<IConfigurationSection>(MockBehavior.Loose);
        mockSection.Setup(x => x.Value).Returns(useBatchProcessing ? "true" : "false");
           _mockConfiguration.Setup(x => x.GetSection("CurlCommandSaver:UseBatchProcessing")).Returns(mockSection.Object);
       }
       else
     {
   _mockConfiguration.Setup(x => x["CsvOutputFolder"]).Returns((string?)null);
          _mockConfiguration.Setup(x => x["CsvFileName"]).Returns("curl_commands");

   // Setup the configuration section approach for other settings
       var mockSection = new Mock<IConfigurationSection>(MockBehavior.Loose);
     mockSection.Setup(x => x.Value).Returns("false"); // UseBatchProcessing = false
             _mockConfiguration.Setup(x => x.GetSection("CurlCommandSaver:UseBatchProcessing")).Returns(mockSection.Object);
  }

   return new CurlCommandSaver(
  _mockLogger.Object,
     _mockConfiguration.Object);
        }

        [TestMethod]
        public void Constructor_WithMissingCsvOutputFolder_DisablesCaptureWithoutLogging()
        {
       // Arrange & Act
 var curlCommandSaver = CreateCurlCommandSaver(configureValidFolder: false);

   // Assert
    Assert.IsNotNull(curlCommandSaver, "CurlCommandSaver should be created even without output folder configured");

        // Capture is opt-in, so leaving it off is normal and the saver is created once per request scope.
        _mockLogger.Verify(x => x.Log(
            It.IsAny<LogLevel>(),
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
        }

        [TestMethod]
        public async Task SaveCurlCommandAsync_WithoutConfiguration_DoesNotCreateFile()
        {
            // Arrange
 var curlCommandSaver = CreateCurlCommandSaver(configureValidFolder: false);
       var request = new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/test");

            // Act
 await curlCommandSaver.SaveCurlCommandAsync(request);
 await curlCommandSaver.FlushAsync();

       // Assert
        string csvFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
 Assert.IsFalse(File.Exists(csvFilePath), "CSV file should NOT be created when configuration is missing");

            // Nothing may be logged either: the command would contain the URL and request body
            _mockLogger.Verify(x => x.Log(
                It.IsAny<LogLevel>(),
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
        }

     [TestMethod]
        public async Task SaveCurlCommandAsync_WithGetRequest_SavesToCsv()
        {
            // Arrange
    var curlCommandSaver = CreateCurlCommandSaver();
     var request = new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/test");
            string memberName = "TestMethod";
            string filePath = "TestFile.cs";
   int lineNumber = 42;

      // Act
            await curlCommandSaver.SaveCurlCommandAsync(
             request,
  memberName,
              filePath,
     lineNumber);

     // Make sure any batched records are processed
   await curlCommandSaver.FlushAsync();

            // Assert
  string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
         Assert.IsTrue(File.Exists(jsonlFilePath), "JSONL file should have been created");
     string fileContent = File.ReadAllText(jsonlFilePath);

    // Check for key components instead of exact string match
         Assert.IsTrue(fileContent.Contains("curl"), "JSONL should contain curl command");
            Assert.IsTrue(fileContent.Contains("example.com"), "JSONL should contain the domain");
            Assert.IsTrue(fileContent.Contains("/api/test"), "JSONL should contain the path");
    Assert.IsTrue(fileContent.Contains("TestMethod"), "JSONL should contain the calling method name");
     }

        [TestMethod]
   public async Task SaveCurlCommandAsync_WithPostRequest_IncludesMethod()
        {
 // Arrange
      var curlCommandSaver = CreateCurlCommandSaver();
   var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/api/test");

      // Act
      await curlCommandSaver.SaveCurlCommandAsync(request);

// Make sure any batched records are processed
   await curlCommandSaver.FlushAsync();

    // Assert
string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
           Assert.IsTrue(File.Exists(jsonlFilePath), "JSONL file should have been created");
           string fileContent = File.ReadAllText(jsonlFilePath);
        Assert.IsTrue(fileContent.Contains("-X POST"), "JSONL should contain the POST method");
 }

        [TestMethod]
     public async Task SaveCurlCommandAsync_WithRequestContent_IncludesData()
        {
       // Arrange
     var curlCommandSaver = CreateCurlCommandSaver();
            var request = new HttpRequestMessage(HttpMethod.Post, "https://example.com/api/test");

          string content = "{\"name\":\"test\",\"value\":\"data\"}";
   request.Content = new StringContent(content, Encoding.UTF8, "application/json");

         // Act
await curlCommandSaver.SaveCurlCommandAsync(request);

    // Make sure any batched records are processed
            await curlCommandSaver.FlushAsync();

            // Assert
    string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
      Assert.IsTrue(File.Exists(jsonlFilePath), "JSONL file should have been created");
            string fileContent = File.ReadAllText(jsonlFilePath);
     Assert.IsTrue(fileContent.Contains("-d"), "JSONL should contain the data parameter");
         Assert.IsTrue(fileContent.Contains("name"), "JSONL should contain the JSON content");
        }

[TestMethod]
        public async Task SaveCurlCommandAsync_MultipleCalls_AppendsToFile()
        {
            // Arrange
            var request1 = new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/first");
 var request2 = new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/second");

         var curlCommandSaver = CreateCurlCommandSaver();

        // Act
    await curlCommandSaver.SaveCurlCommandAsync(request1);
    await curlCommandSaver.SaveCurlCommandAsync(request2);

            // Make sure any batched records are processed
            await curlCommandSaver.FlushAsync();

       // Assert
            string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
   Assert.IsTrue(File.Exists(jsonlFilePath), "JSONL file should have been created");
     string fileContent = File.ReadAllText(jsonlFilePath);
      Assert.IsTrue(fileContent.Contains("api/first"), "JSONL should contain the first request");
  Assert.IsTrue(fileContent.Contains("api/second"), "JSONL should contain the second request");

  // Check that we have at least 2 JSON lines (2 records)
            string[] lines = fileContent.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
      Assert.IsTrue(lines.Length >= 2, "JSONL should contain at least 2 records");
        }

  [TestMethod]
        public async Task SaveCurlCommandAsync_WithNullRequest_HandlesGracefully()
        {
            // Arrange
          var curlCommandSaver = CreateCurlCommandSaver();
            HttpRequestMessage? request = null;

            // Act
    await curlCommandSaver.SaveCurlCommandAsync(request);

     // Make sure any batched records are processed
            await curlCommandSaver.FlushAsync();

   // Assert
         string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
   Assert.IsTrue(File.Exists(jsonlFilePath), "JSONL file should have been created even with null request");

       // Additional validation for null request handling
       string fileContent = File.ReadAllText(jsonlFilePath);
  Assert.IsTrue(fileContent.Contains("curl"), "JSONL should contain the basic curl command");
        }

        [TestMethod]
        public async Task DisposeAsync_WithPendingBatchedRecords_WritesRecordsToFile()
        {
            // Arrange: batching on, one record stays queued (below the default batch size of 100)
            var curlCommandSaver = CreateCurlCommandSaver(useBatchProcessing: true);
            await curlCommandSaver.SaveCurlCommandAsync(
                new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/dispose-async"));
            string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
            Assert.IsFalse(File.Exists(jsonlFilePath), "Record should still be pending before dispose");

            // Act
            await curlCommandSaver.DisposeAsync();

            // Assert
            Assert.IsTrue(File.Exists(jsonlFilePath), "DisposeAsync should flush pending records");
            StringAssert.Contains(File.ReadAllText(jsonlFilePath), "/api/dispose-async");
        }

        [TestMethod]
        public async Task Dispose_WithPendingBatchedRecords_WritesRecordsToFile()
        {
            // Arrange
            var curlCommandSaver = CreateCurlCommandSaver(useBatchProcessing: true);
            await curlCommandSaver.SaveCurlCommandAsync(
                new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/dispose-sync"));
            string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
            Assert.IsFalse(File.Exists(jsonlFilePath), "Record should still be pending before dispose");

            // Act
            curlCommandSaver.Dispose();

            // Assert
            Assert.IsTrue(File.Exists(jsonlFilePath), "Dispose should flush pending records");
            StringAssert.Contains(File.ReadAllText(jsonlFilePath), "/api/dispose-sync");
        }

        [TestMethod]
        public async Task DisposeAsync_CalledTwice_DoesNotThrowOrDuplicateRecords()
        {
            // Arrange
            var curlCommandSaver = CreateCurlCommandSaver(useBatchProcessing: true);
            await curlCommandSaver.SaveCurlCommandAsync(
                new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/twice"));

            // Act
            await curlCommandSaver.DisposeAsync();
            await curlCommandSaver.DisposeAsync();
            curlCommandSaver.Dispose();

            // Assert
            string[] lines = File.ReadAllLines(Path.Combine(_tempDirectory, "curl_commands.jsonl"));
            Assert.AreEqual(1, lines.Length, "Record should be written exactly once");
        }

        [TestMethod]
        public async Task Dispose_OneInstance_OtherInstancesCanStillSave()
        {
            // Arrange: the file lock is shared across instances, so disposing one must not break another
            var disposedSaver = CreateCurlCommandSaver();
            var activeSaver = CreateCurlCommandSaver();

            // Act
            disposedSaver.Dispose();
            await activeSaver.SaveCurlCommandAsync(
                new HttpRequestMessage(HttpMethod.Get, "https://example.com/api/after-other-dispose"));

            // Assert
            string jsonlFilePath = Path.Combine(_tempDirectory, "curl_commands.jsonl");
            Assert.IsTrue(File.Exists(jsonlFilePath), "Second instance should still write after the first is disposed");
            StringAssert.Contains(File.ReadAllText(jsonlFilePath), "/api/after-other-dispose");
        }
    }
}
