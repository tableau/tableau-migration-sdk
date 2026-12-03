//
//  Copyright (c) 2026, Salesforce, Inc.
//  SPDX-License-Identifier: Apache-2
//  
//  Licensed under the Apache License, Version 2.0 (the "License") 
//  you may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//  
//  http://www.apache.org/licenses/LICENSE-2.0
//  
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//

using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using Moq;
using Tableau.Migration.Content;
using Tableau.Migration.Engine.Manifest;
using Tableau.Migration.Engine.Manifest.Logging;
using Xunit;

namespace Tableau.Migration.Tests.Unit.Engine.Manifest
{
    public sealed class LoggingMigrationManifestEntryCollectionTests
    {
        #region - Test Classes -

        public class LoggingMigrationManifestEntryCollectionTest : AutoFixtureTestBase
        {
            protected readonly MockSharedResourcesLocalizer MockLocalizer;
            protected readonly Mock<ILoggerFactory> MockLoggerFactory;
            protected readonly Mock<ILogger<MigrationManifestContentTypePartition>> MockLogger;

            public LoggingMigrationManifestEntryCollectionTest()
            {
                MockLocalizer = new();

                MockLogger = Create<Mock<ILogger<MigrationManifestContentTypePartition>>>();
                MockLoggerFactory = Freeze<Mock<ILoggerFactory>>();
                MockLoggerFactory.Setup(x => x.CreateLogger(It.IsAny<string>()))
                    .Returns(MockLogger.Object);
            }

            protected LoggingMigrationManifestEntryCollection CreateCollection(IMigrationManifestEntryCollection? copy = null)
                => new(MockLocalizer.Object, MockLoggerFactory.Object, copy);
        }

        #endregion

        #region - Ctor -

        public sealed class Ctor : LoggingMigrationManifestEntryCollectionTest
        {
            [Fact]
            public void IntializesEmpty()
            {
                var c = CreateCollection();
                Assert.Empty(c);
            }

            [Fact]
            public void CopiedEntriesLogFailures()
            {
                // Previous run: one entry migrated and mapped to a new location.
                var previous = new MigrationManifestEntryCollection();
                var previousEntry = previous.GetOrCreatePartition<IWorkbook>()
                    .GetEntryBuilder(1)
                    .CreateEntries<ContentReferenceStub, IMigrationManifestEntryEditor>(
                        [Create<ContentReferenceStub>()], (_, e) => e, 1)
                    .Single();

                var mappedLocation = Create<ContentLocation>();
                previousEntry.MapToDestination(mappedLocation);
                previousEntry.SetMigrated();

                var c = CreateCollection(previous);

                var entry = (IMigrationManifestEntryEditor)Assert.Single(c);

                // Copied entries are reset for the new run, but keep long-term state.
                Assert.Equal(MigrationManifestEntryStatus.Pending, entry.Status);
                Assert.True(entry.HasMigrated);
                Assert.Equal(mappedLocation, entry.MappedLocation);
                Assert.Equal(previousEntry.Source, entry.Source);

                // Failing a copied entry must not throw and must keep the original error.
                var error = new Exception("Original error.");
                var ex = Record.Exception(() => entry.SetFailed(error));

                Assert.Null(ex);
                Assert.Equal(MigrationManifestEntryStatus.Error, entry.Status);
                Assert.Same(error, Assert.Single(entry.Errors));

                MockLogger.VerifyErrors(Times.Once);
            }
        }

        #endregion
    }
}
