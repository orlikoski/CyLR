using System;
using System.IO;
using System.Collections.Generic;
using CyLR;
using Xunit;

namespace CyLRTests
{
    public sealed class TestLogger : IDisposable
    {
        private const string Timestamp = "2024-05-06T07:08:09";
        private readonly TempFolder folder = new TempFolder();

        public void Dispose()
        {
            folder.Dispose();
        }

        private Logger CreateLogger()
        {
            var logger = new Logger { clock = () => new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc) };
            logger.LoggingOptions["output_file_path"] = folder.Combine("test.log");
            return logger;
        }

        [Fact]
        public void TestLoggerLevelConfigs(){
            var logger = CreateLogger();

            // Defaults
            logger.Setup();

            Assert.Equal(CyLR.Logger.Level.trace, logger.fileLevel);
            Assert.Equal(CyLR.Logger.Level.info, logger.consoleLevel);
            logger.TearDown();

            // Warn and Error
            logger.LoggingOptions["output_file_min_level"] = "warn";
            logger.LoggingOptions["output_console_min_level"] = "error";

            logger.Setup();

            Assert.Equal(CyLR.Logger.Level.warn, logger.fileLevel);
            Assert.Equal(CyLR.Logger.Level.error, logger.consoleLevel);
            logger.TearDown();

            // Error and Warn
            logger.LoggingOptions["output_file_min_level"] = "error";
            logger.LoggingOptions["output_console_min_level"] = "warn";

            logger.Setup();

            Assert.Equal(CyLR.Logger.Level.error, logger.fileLevel);
            Assert.Equal(CyLR.Logger.Level.warn, logger.consoleLevel);

            // Test each of the levels for both output formats
            List<CyLR.Logger.Level> levels = new List<CyLR.Logger.Level>{
                CyLR.Logger.Level.trace,
                CyLR.Logger.Level.debug,
                CyLR.Logger.Level.info,
                CyLR.Logger.Level.warn,
                CyLR.Logger.Level.error,
                CyLR.Logger.Level.critical,
                CyLR.Logger.Level.none
            };

            logger.TearDown();

            foreach (var l in levels)
            {
                logger.LoggingOptions["output_file_min_level"] = l.ToString();
                logger.LoggingOptions["output_console_min_level"] = l.ToString();

                logger.Setup();

                Assert.Equal(l, logger.fileLevel);
                Assert.Equal(l, logger.consoleLevel);

                logger.TearDown();
            }
        }

        [Fact]
        public void TestLoggerFormats(){
            var logger = CreateLogger();

            logger.Setup();

            logger.logger(CyLR.Logger.Level.warn, "This is a warning!");
            var expected = Timestamp + " [warn] This is a warning!\n";
            var actual = logger.logMessages;

            Assert.Equal(expected, actual);
            
            logger.TearDown();
        }

        [Fact]
        public void TestLoggerLevelMessages(){
            var logger = CreateLogger();
            string expected;
            string actual;

            logger.Setup();

            logger.trace("This is a trace!");
            expected = Timestamp + " [trace] This is a trace!\n";
            actual = logger.logMessages;
            Assert.Equal(expected, actual);
            logger.logMessages = "";

            logger.debug("This is a debug!");
            expected = Timestamp + " [debug] This is a debug!\n";
            actual = logger.logMessages;
            Assert.Equal(expected, actual);
            logger.logMessages = "";

            logger.info("This is a info!");
            expected = Timestamp + " [info] This is a info!\n";
            actual = logger.logMessages;
            Assert.Equal(expected, actual);
            logger.logMessages = "";

            logger.warn("This is a warning!");
            expected = Timestamp + " [warn] This is a warning!\n";
            actual = logger.logMessages;
            Assert.Equal(expected, actual);
            logger.logMessages = "";

            logger.error("This is a error!");
            expected = Timestamp + " [error] This is a error!\n";
            actual = logger.logMessages;
            Assert.Equal(expected, actual);
            logger.logMessages = "";

            logger.critical("This is a critical!");
            expected = Timestamp + " [critical] This is a critical!\n";
            actual = logger.logMessages;
            Assert.Equal(expected, actual);
            logger.logMessages = "";

            logger.none("This is a none!");
            expected = Timestamp + " [none] This is a none!\n";
            actual = logger.logMessages;
            Assert.Equal(expected, actual);

            logger.TearDown();

            var lines = File.ReadAllLines(folder.Combine("test.log"));
            Assert.Equal(7, lines.Length);
            Assert.Equal(Timestamp + " [trace] This is a trace!", lines[0]);
        }
    }
}