using System.Collections.Generic;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications.RssSync;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests.RssSync
{
    [TestFixture]
    public class IndexerTagSpecificationFixture : CoreTest<IndexerTagSpecification>
    {
        private IndexerTagSpecification _specification;

        private RemoteMovie _parseResultMulti;
        private IndexerDefinition _fakeIndexerDefinition;
        private Movie _fakeMovie;
        private ReleaseInfo _fakeRelease;

        [SetUp]
        public void Setup()
        {
            _fakeIndexerDefinition = new IndexerDefinition
            {
                Tags = new HashSet<int>()
            };

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.Get(It.IsAny<int>()))
                .Throws(new ModelNotFoundException(typeof(IndexerDefinition), -1));

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.Get(1))
                .Returns(_fakeIndexerDefinition);

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.All())
                .Returns(() => new List<IndexerDefinition> { _fakeIndexerDefinition });

            _specification = Mocker.Resolve<IndexerTagSpecification>();

            _fakeMovie = Builder<Movie>.CreateNew()
                .With(c => c.Monitored = true)
                .With(c => c.Tags = new HashSet<int>())
                .Build();

            _fakeRelease = new ReleaseInfo
            {
                IndexerId = 1
            };

            _parseResultMulti = new RemoteMovie
            {
                Movie = _fakeMovie,
                Release = _fakeRelease
            };
        }

        [Test]
        public void indexer_and_movie_without_tags_should_return_true()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int>();
            _fakeMovie.Tags = new HashSet<int>();

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void indexer_with_tags_movie_without_tags_should_return_false()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int> { 123 };
            _fakeMovie.Tags = new HashSet<int>();

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeFalse();
        }

        [Test]
        public void indexer_without_tags_movie_with_tags_should_return_true()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int>();
            _fakeMovie.Tags = new HashSet<int> { 123 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void indexer_with_tags_movie_with_matching_tags_should_return_true()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int> { 123, 456 };
            _fakeMovie.Tags = new HashSet<int> { 123, 789 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void indexer_with_tags_movie_with_different_tags_should_return_false()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int> { 456 };
            _fakeMovie.Tags = new HashSet<int> { 123, 789 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeFalse();
        }

        [Test]
        public void movie_with_tag_matching_exclusive_indexer_should_reject_release_from_untagged_indexer()
        {
            var exclusiveIndexerDefinition = new IndexerDefinition
            {
                Id = 2,
                Tags = new HashSet<int> { 123 },
                ExclusiveForTags = true,
                EnableRss = true
            };

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.All())
                .Returns(new List<IndexerDefinition> { _fakeIndexerDefinition, exclusiveIndexerDefinition });

            _fakeIndexerDefinition.Tags = new HashSet<int>();
            _fakeMovie.Tags = new HashSet<int> { 123 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeFalse();
        }

        [Test]
        public void movie_with_tag_matching_exclusive_indexer_should_accept_release_from_exclusive_indexer()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int> { 123 };
            _fakeIndexerDefinition.ExclusiveForTags = true;
            _fakeIndexerDefinition.EnableRss = true;
            _fakeMovie.Tags = new HashSet<int> { 123 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void movie_with_tag_matching_exclusive_indexer_should_accept_release_from_other_indexer_with_matching_tags()
        {
            var exclusiveIndexerDefinition = new IndexerDefinition
            {
                Id = 2,
                Tags = new HashSet<int> { 123 },
                ExclusiveForTags = true,
                EnableRss = true
            };

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.All())
                .Returns(new List<IndexerDefinition> { _fakeIndexerDefinition, exclusiveIndexerDefinition });

            _fakeIndexerDefinition.Tags = new HashSet<int> { 123 };
            _fakeMovie.Tags = new HashSet<int> { 123 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void movie_without_matching_tag_should_accept_release_from_untagged_indexer_when_exclusive_indexer_exists()
        {
            var exclusiveIndexerDefinition = new IndexerDefinition
            {
                Id = 2,
                Tags = new HashSet<int> { 456 },
                ExclusiveForTags = true,
                EnableRss = true
            };

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.All())
                .Returns(new List<IndexerDefinition> { _fakeIndexerDefinition, exclusiveIndexerDefinition });

            _fakeIndexerDefinition.Tags = new HashSet<int>();
            _fakeMovie.Tags = new HashSet<int> { 123 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void movie_with_matching_tag_should_accept_release_from_untagged_indexer_when_exclusive_flag_is_off()
        {
            var taggedIndexerDefinition = new IndexerDefinition
            {
                Id = 2,
                Tags = new HashSet<int> { 123 },
                ExclusiveForTags = false,
                EnableRss = true
            };

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.All())
                .Returns(new List<IndexerDefinition> { _fakeIndexerDefinition, taggedIndexerDefinition });

            _fakeIndexerDefinition.Tags = new HashSet<int>();
            _fakeMovie.Tags = new HashSet<int> { 123 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void movie_with_tag_matching_disabled_exclusive_indexer_should_accept_release_from_untagged_indexer()
        {
            var exclusiveIndexerDefinition = new IndexerDefinition
            {
                Id = 2,
                Tags = new HashSet<int> { 123 },
                ExclusiveForTags = true
            };

            Mocker
                .GetMock<IIndexerFactory>()
                .Setup(m => m.All())
                .Returns(new List<IndexerDefinition> { _fakeIndexerDefinition, exclusiveIndexerDefinition });

            _fakeIndexerDefinition.Tags = new HashSet<int>();
            _fakeMovie.Tags = new HashSet<int> { 123 };

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void release_without_indexerid_should_return_true()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int> { 456 };
            _fakeMovie.Tags = new HashSet<int> { 123, 789 };
            _fakeRelease.IndexerId = 0;

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria { MonitoredEpisodesOnly = true })).Accepted.Should().BeTrue();
        }

        [Test]
        public void release_with_invalid_indexerid_should_return_true()
        {
            _fakeIndexerDefinition.Tags = new HashSet<int> { 456 };
            _fakeMovie.Tags = new HashSet<int> { 123, 789 };
            _fakeRelease.IndexerId = 2;

            _specification.IsSatisfiedBy(_parseResultMulti, new ReleaseDecisionInformation(false, new MovieSearchCriteria { MonitoredEpisodesOnly = true })).Accepted.Should().BeTrue();
        }
    }
}
