// -------------------------------------------------------------------------------------------------------------------------------
// <copyright file="AnnotationExtensionsTestFixture.cs" company="Starion Group S.A.">
//    Copyright (c) 2015-2026 Starion Group S.A.
//
//    Authors: Sam Gerené, Alex Vorobiev, Alexander van Delft, Nathanael Smiechowski, Antoine Théate
//
//    This file is part of CDP4-COMET SDK Community Edition
//
//    The CDP4-COMET SDK Community Edition is free software; you can redistribute it and/or
//    modify it under the terms of the GNU Lesser General Public
//    License as published by the Free Software Foundation; either
//    version 3 of the License, or (at your option) any later version.
//
//    The CDP4-COMET SDK Community Edition is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
//    Lesser General Public License for more details.
//
//    You should have received a copy of the GNU Lesser General Public License
//    along with this program; if not, write to the Free Software Foundation,
//    Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301, USA.
// </copyright>
// -------------------------------------------------------------------------------------------------------------------------------

namespace CDP4Common.Tests.Extensions
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;

    using CDP4Common.CommonData;
    using CDP4Common.EngineeringModelData;
    using CDP4Common.Extensions;
    using CDP4Common.ReportingData;
    using CDP4Common.SiteDirectoryData;
    using CDP4Common.Types;

    using NUnit.Framework;

    /// <summary>
    /// Suite of tests for the <see cref="AnnotationExtensions"/> class
    /// </summary>
    [TestFixture]
    public class AnnotationExtensionsTestFixture
    {
        private readonly Uri uri = new Uri("http://www.stariongroup.eu");

        private ConcurrentDictionary<CacheKey, Lazy<Thing>> cache;
        private EngineeringModel model;
        private Iteration iteration;
        private RequirementsSpecification specification;
        private Requirement requirement;
        private Requirement otherRequirement;

        [SetUp]
        public void SetUp()
        {
            this.cache = new ConcurrentDictionary<CacheKey, Lazy<Thing>>();

            this.model = new EngineeringModel(Guid.NewGuid(), this.cache, this.uri);
            this.iteration = new Iteration(Guid.NewGuid(), this.cache, this.uri);
            this.model.Iteration.Add(this.iteration);

            this.specification = new RequirementsSpecification(Guid.NewGuid(), this.cache, this.uri) { ShortName = "SPEC" };
            this.requirement = new Requirement(Guid.NewGuid(), this.cache, this.uri) { ShortName = "REQ1" };
            this.otherRequirement = new Requirement(Guid.NewGuid(), this.cache, this.uri) { ShortName = "REQ2" };

            this.iteration.RequirementsSpecification.Add(this.specification);
            this.specification.Requirement.Add(this.requirement);
            this.specification.Requirement.Add(this.otherRequirement);
        }

        [Test]
        public void VerifyQueryAnnotations()
        {
            var primaryOnly = this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "C" }, this.requirement, null);
            var relatedOnly = this.AddAnnotation(new ChangeRequest(Guid.NewGuid(), this.cache, this.uri) { ShortName = "a" }, null, this.requirement);
            var both = this.AddAnnotation(new ActionItem(Guid.NewGuid(), this.cache, this.uri) { ShortName = "B" }, this.requirement, this.requirement);
            var note = this.AddAnnotation(new EngineeringModelDataNote(Guid.NewGuid(), this.cache, this.uri), this.requirement, null);
            var onModel = this.AddAnnotation(new ContractChangeNotice(Guid.NewGuid(), this.cache, this.uri) { ShortName = "D" }, this.model, null);
            this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "UNRELATED" }, null, null);

            // a thing without a container, and one whose container is not part of an engineering model
            var detached = new Requirement(this.requirement.Iid, this.cache, this.uri);
            var siteDirectory = new SiteDirectory(Guid.NewGuid(), this.cache, this.uri);
            var domain = new DomainOfExpertise(Guid.NewGuid(), this.cache, this.uri);
            siteDirectory.Domain.Add(domain);

            Assert.Multiple(() =>
            {
                Assert.That(((Thing)null).QueryAnnotations(), Is.Empty);
                Assert.That(detached.QueryAnnotations(), Is.Empty);
                Assert.That(domain.QueryAnnotations(), Is.Empty);
                Assert.That(siteDirectory.QueryAnnotations(), Is.Empty);
                Assert.That(this.otherRequirement.QueryAnnotations(), Is.Empty);

                Assert.That(this.requirement.QueryAnnotations(), Is.EqualTo(new EngineeringModelDataAnnotation[] { relatedOnly, both, primaryOnly, note }), "ordered by short-name, each annotation once");
                Assert.That(this.requirement.Clone(false).QueryAnnotations(), Is.EqualTo(this.requirement.QueryAnnotations()));

                Assert.That(this.model.QueryAnnotations(), Is.EqualTo(new EngineeringModelDataAnnotation[] { onModel }));
                Assert.That(this.model.Clone(false).QueryAnnotations(), Is.EqualTo(new EngineeringModelDataAnnotation[] { onModel }));
            });
        }

        [Test]
        public void VerifyQueryAnnotationsOfAThingInMultipleIterations()
        {
            var frozenOn = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

            var frozenIteration = new Iteration(Guid.NewGuid(), this.cache, this.uri) { IterationSetup = new IterationSetup { FrozenOn = frozenOn } };
            this.iteration.IterationSetup = new IterationSetup();
            this.model.Iteration.Add(frozenIteration);

            // a thing keeps its iid in the next iteration
            var frozenSpecification = new RequirementsSpecification(this.specification.Iid, this.cache, this.uri);
            var frozenRequirement = new Requirement(this.requirement.Iid, this.cache, this.uri);
            frozenIteration.RequirementsSpecification.Add(frozenSpecification);
            frozenSpecification.Requirement.Add(frozenRequirement);

            // a reference from a data source does not state the iteration, so it may refer to the thing in either of them
            var before = this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "A", CreatedOn = frozenOn.AddDays(-1) }, this.requirement, null);
            var atFreeze = this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "B", CreatedOn = frozenOn }, null, this.requirement);
            var after = this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "C", CreatedOn = frozenOn.AddTicks(1) }, frozenRequirement, frozenRequirement);
            var onIteration = this.AddAnnotation(new EngineeringModelDataNote(Guid.NewGuid(), this.cache, this.uri) { CreatedOn = frozenOn.AddDays(1) }, frozenIteration, null);
            var onModel = this.AddAnnotation(new EngineeringModelDataNote(Guid.NewGuid(), this.cache, this.uri) { CreatedOn = frozenOn.AddDays(1) }, this.model, null);

            var annotations = new Thing[] { this.requirement, frozenRequirement, frozenIteration, this.model }.QueryAnnotations();

            Assert.Multiple(() =>
            {
                Assert.That(this.requirement.QueryAnnotations(), Is.EqualTo(new[] { before, atFreeze, after }), "the active iteration has all annotations");
                Assert.That(frozenRequirement.QueryAnnotations(), Is.EqualTo(new[] { before, atFreeze }), "an annotation that is created after the freeze is not about the frozen iteration");
                Assert.That(frozenRequirement.QueryReviewRequests(), Is.EqualTo(new[] { before, atFreeze }));
                Assert.That(frozenIteration.QueryAnnotations(), Is.Empty);
                Assert.That(this.model.QueryAnnotations(), Is.EqualTo(new[] { onModel }), "a thing outside an iteration is never frozen");

                Assert.That(annotations[this.requirement], Is.EqualTo(new[] { before, atFreeze, after }));
                Assert.That(annotations[frozenRequirement], Is.EqualTo(new[] { before, atFreeze }));
                Assert.That(annotations[frozenIteration], Is.Empty);
                Assert.That(annotations[this.model], Is.EqualTo(new[] { onModel }));
            });

            frozenIteration.IterationSetup.FrozenOn = null;

            Assert.That(frozenIteration.QueryAnnotations(), Is.EqualTo(new[] { onIteration }));
        }

        [Test]
        public void VerifyQueryAnnotationsIgnoresUnresolvedReferences()
        {
            // a reference that could not be resolved refers to a placeholder without an iid
            var placeholder = new Requirement(Guid.Empty, null, null);
            this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri), placeholder, placeholder);

            var newRequirement = new Requirement(Guid.Empty, this.cache, this.uri);
            this.specification.Requirement.Add(newRequirement);

            Assert.Multiple(() =>
            {
                Assert.That(newRequirement.QueryAnnotations(), Is.Empty);
                Assert.That(new Thing[] { newRequirement }.QueryAnnotations()[newRequirement], Is.Empty);
            });
        }

        [Test]
        public void VerifyQueryAnnotationsForManyThings()
        {
            this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "B" }, this.requirement, this.requirement);
            this.AddAnnotation(new ChangeRequest(Guid.NewGuid(), this.cache, this.uri) { ShortName = "A" }, this.requirement, this.otherRequirement);
            this.AddAnnotation(new EngineeringModelDataNote(Guid.NewGuid(), this.cache, this.uri), this.model, null);

            // an annotation whose reference could not be resolved must not get in the way
            var unresolved = new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri);
            unresolved.RelatedThing.Add(new ModellingThingReference(Guid.NewGuid(), this.cache, this.uri));
            this.model.ModellingAnnotation.Add(unresolved);

            var clone = this.requirement.Clone(false);
            var outsideModel = new DomainOfExpertise(Guid.NewGuid(), this.cache, this.uri);

            var otherModel = new EngineeringModel(Guid.NewGuid(), this.cache, this.uri);
            var otherModelNote = new EngineeringModelDataNote(Guid.NewGuid(), this.cache, this.uri) { PrimaryAnnotatedThing = new ModellingThingReference(otherModel) };
            otherModel.GenericNote.Add(otherModelNote);

            var things = new Thing[] { this.requirement, this.otherRequirement, this.model, this.specification, clone, outsideModel, otherModel };

            var annotations = things.Concat(new Thing[] { null, this.requirement }).QueryAnnotations();

            Assert.Multiple(() =>
            {
                Assert.That(annotations.Keys, Is.EquivalentTo(things), "one entry per distinct thing");

                foreach (var thing in things)
                {
                    Assert.That(annotations[thing], Is.EqualTo(thing.QueryAnnotations()), $"{thing.ClassKind} must match the query for a single thing");
                }

                Assert.That(annotations[this.requirement].Select(x => x.DescribeShortName()), Is.EqualTo(new[] { "A", "B" }));
                Assert.That(annotations[clone], Has.Count.EqualTo(2));
                Assert.That(annotations[this.specification], Is.Empty);
                Assert.That(annotations[outsideModel], Is.Empty);
                Assert.That(annotations[otherModel].Single(), Is.SameAs(otherModelNote));

                Assert.That(Array.Empty<Thing>().QueryAnnotations(), Is.Empty);
                Assert.That(() => ((IEnumerable<Thing>)null).QueryAnnotations(), Throws.TypeOf<ArgumentNullException>());
            });
        }

        [Test]
        public void VerifyQueryReviewRequests()
        {
            var waiver = this.AddAnnotation(new RequestForWaiver(Guid.NewGuid(), this.cache, this.uri) { ShortName = "C" }, this.requirement, null);
            var deviation = this.AddAnnotation(new RequestForDeviation(Guid.NewGuid(), this.cache, this.uri) { ShortName = "B" }, this.requirement, null);
            var discrepancy = this.AddAnnotation(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "A" }, null, this.requirement);
            this.AddAnnotation(new ChangeRequest(Guid.NewGuid(), this.cache, this.uri) { ShortName = "D" }, this.requirement, null);
            this.AddAnnotation(new EngineeringModelDataNote(Guid.NewGuid(), this.cache, this.uri), this.requirement, null);

            Assert.Multiple(() =>
            {
                Assert.That(((Thing)null).QueryReviewRequests(), Is.Empty);
                Assert.That(this.otherRequirement.QueryReviewRequests(), Is.Empty);
                Assert.That(this.requirement.QueryReviewRequests(), Is.EqualTo(new ModellingAnnotationItem[] { discrepancy, deviation, waiver }));
            });
        }

        [Test]
        public void VerifyIsReviewRequest()
        {
            Assert.Multiple(() =>
            {
                Assert.That(new ReviewItemDiscrepancy().IsReviewRequest(), Is.True);
                Assert.That(new RequestForDeviation().IsReviewRequest(), Is.True);
                Assert.That(new RequestForWaiver().IsReviewRequest(), Is.True);

                Assert.That(new ChangeRequest().IsReviewRequest(), Is.False);
                Assert.That(new ChangeProposal().IsReviewRequest(), Is.False);
                Assert.That(new ActionItem().IsReviewRequest(), Is.False);
                Assert.That(new ContractChangeNotice().IsReviewRequest(), Is.False);
                Assert.That(new EngineeringModelDataNote().IsReviewRequest(), Is.False);
                Assert.That(((GenericAnnotation)null).IsReviewRequest(), Is.False);
            });
        }

        [TestCase(AnnotationStatusKind.OPEN, true, AnnotationState.Open)]
        [TestCase(AnnotationStatusKind.DONE, false, AnnotationState.Resolved)]
        [TestCase(AnnotationStatusKind.CLOSED, false, AnnotationState.Resolved)]
        [TestCase(AnnotationStatusKind.INVALID, false, AnnotationState.Resolved)]
        [TestCase(AnnotationStatusKind.WONTFIX, false, AnnotationState.Resolved)]
        [TestCase(AnnotationStatusKind.NOT_APPLICABLE, false, AnnotationState.Resolved)]
        public void VerifyIsOpenAndQueryStateAndDescribeStatusPerStatus(AnnotationStatusKind status, bool isOpen, AnnotationState state)
        {
            var annotation = new ReviewItemDiscrepancy { Status = status };

            Assert.Multiple(() =>
            {
                Assert.That(annotation.IsOpen(), Is.EqualTo(isOpen));
                Assert.That(new[] { annotation }.QueryState(), Is.EqualTo(state));
                Assert.That(annotation.DescribeStatus(), Is.EqualTo(status.ToString()));
            });
        }

        [Test]
        public void VerifyIsOpenAndQueryStateAndDescribeStatusWithoutStatus()
        {
            var open = new ReviewItemDiscrepancy { Status = AnnotationStatusKind.OPEN };
            var closed = new ChangeRequest { Status = AnnotationStatusKind.CLOSED };
            var note = new EngineeringModelDataNote();
            var siteDirectoryAnnotation = new SiteDirectoryDataAnnotation();

            Assert.Multiple(() =>
            {
                Assert.That(note.IsOpen(), Is.False);
                Assert.That(siteDirectoryAnnotation.IsOpen(), Is.False);
                Assert.That(((GenericAnnotation)null).IsOpen(), Is.False);

                Assert.That(note.DescribeStatus(), Is.Empty);
                Assert.That(siteDirectoryAnnotation.DescribeStatus(), Is.Empty);
                Assert.That(((GenericAnnotation)null).DescribeStatus(), Is.Empty);

                Assert.That(Array.Empty<GenericAnnotation>().QueryState(), Is.EqualTo(AnnotationState.None));
                Assert.That(new[] { note }.QueryState(), Is.EqualTo(AnnotationState.Resolved));
                Assert.That(new GenericAnnotation[] { closed, note, open }.QueryState(), Is.EqualTo(AnnotationState.Open));
                Assert.That(() => ((IEnumerable<GenericAnnotation>)null).QueryState(), Throws.TypeOf<ArgumentNullException>());
            });
        }

        [TestCase(ClassKind.ReviewItemDiscrepancy, "Review Item Discrepancy", "RID")]
        [TestCase(ClassKind.RequestForDeviation, "Request for Deviation", "RFD")]
        [TestCase(ClassKind.RequestForWaiver, "Request for Waiver", "RFW")]
        [TestCase(ClassKind.ChangeRequest, "Change Request", "CR")]
        [TestCase(ClassKind.ChangeProposal, "Change Proposal", "CP")]
        [TestCase(ClassKind.EngineeringModelDataNote, "Model Note", "NOTE")]
        [TestCase(ClassKind.ActionItem, "Action Item", "AI")]
        [TestCase(ClassKind.ContractChangeNotice, "Contract Change Notice", "CCN")]
        public void VerifyQueryAnnotationNameAndAcronym(ClassKind classKind, string name, string acronym)
        {
            Assert.Multiple(() =>
            {
                Assert.That(classKind.QueryAnnotationName(), Is.EqualTo(name));
                Assert.That(classKind.QueryAnnotationAcronym(), Is.EqualTo(acronym));
            });
        }

        [Test]
        public void VerifyThatEveryEngineeringModelAnnotationHasANameAndAnAcronym()
        {
            var classKinds = typeof(EngineeringModelDataAnnotation).Assembly.GetTypes()
                .Where(x => !x.IsAbstract && typeof(EngineeringModelDataAnnotation).IsAssignableFrom(x))
                .Select(x => ((Thing)Activator.CreateInstance(x)).ClassKind)
                .ToList();

            Assert.Multiple(() =>
            {
                Assert.That(classKinds, Has.Count.EqualTo(8));
                Assert.That(classKinds.Select(x => x.QueryAnnotationName()), Is.Unique);
                Assert.That(classKinds.Select(x => x.QueryAnnotationAcronym()), Is.Unique);

                Assert.That(() => ClassKind.Requirement.QueryAnnotationName(), Throws.TypeOf<ArgumentException>());
                Assert.That(() => ClassKind.Requirement.QueryAnnotationAcronym(), Throws.TypeOf<ArgumentException>());
            });
        }

        [Test]
        public void VerifyDescribeKindAndDescribeShortName()
        {
            Assert.Multiple(() =>
            {
                Assert.That(new ReviewItemDiscrepancy().DescribeKind(), Is.EqualTo("Review Item Discrepancy"));
                Assert.That(new SiteDirectoryDataAnnotation().DescribeKind(), Is.EqualTo("SiteDirectoryDataAnnotation"));
                Assert.That(() => ((GenericAnnotation)null).DescribeKind(), Throws.TypeOf<ArgumentNullException>());

                Assert.That(new ReviewItemDiscrepancy { ShortName = "RID1" }.DescribeShortName(), Is.EqualTo("RID1"));
                Assert.That(new ReviewItemDiscrepancy { ShortName = " " }.DescribeShortName(), Is.EqualTo("RID"));
                Assert.That(new EngineeringModelDataNote().DescribeShortName(), Is.EqualTo("NOTE"));
                Assert.That(new SiteDirectoryDataAnnotation().DescribeShortName(), Is.EqualTo("SiteDirectoryDataAnnotation"));
                Assert.That(() => ((GenericAnnotation)null).DescribeShortName(), Throws.TypeOf<ArgumentNullException>());
            });
        }

        [Test]
        public void VerifySuggestAnnotationShortName()
        {
            var first = this.requirement.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy);

            this.model.ModellingAnnotation.Add(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = first });
            this.model.ModellingAnnotation.Add(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = "REQ1-RID-003" });
            var second = this.requirement.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy);

            this.model.ModellingAnnotation.Add(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = second });

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo("REQ1-RID-001"));
                Assert.That(second, Is.EqualTo("REQ1-RID-002"), "the first free number");
                Assert.That(this.requirement.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy), Is.EqualTo("REQ1-RID-004"));
                Assert.That(this.requirement.SuggestAnnotationShortName(ClassKind.ChangeRequest), Is.EqualTo("REQ1-CR-001"));
                Assert.That(this.otherRequirement.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy), Is.EqualTo("REQ2-RID-001"));

                // neither an engineering model nor a missing thing has a short-name to start with
                Assert.That(this.model.SuggestAnnotationShortName(ClassKind.ActionItem), Is.EqualTo("AI-001"));
                Assert.That(((Thing)null).SuggestAnnotationShortName(ClassKind.ActionItem), Is.EqualTo("AI-001"));

                Assert.That(() => this.requirement.SuggestAnnotationShortName(ClassKind.Requirement), Throws.TypeOf<ArgumentException>());
            });
        }

        [Test]
        public void VerifySuggestAnnotationShortNameForAThingThatIsNotADefinedThing()
        {
            var book = new Book(Guid.NewGuid(), this.cache, this.uri) { ShortName = "BK1" };
            this.model.Book.Add(book);

            var possibleFiniteState = new PossibleFiniteState(Guid.NewGuid(), this.cache, this.uri) { ShortName = "ON" };
            var possibleFiniteStateList = new PossibleFiniteStateList(Guid.NewGuid(), this.cache, this.uri) { ShortName = "MODE" };
            possibleFiniteStateList.PossibleState.Add(possibleFiniteState);
            this.iteration.PossibleFiniteStateList.Add(possibleFiniteStateList);

            // the short-names of these two are derived from the possible state and the possible state list
            var actualFiniteState = new ActualFiniteState(Guid.NewGuid(), this.cache, this.uri);
            actualFiniteState.PossibleState.Add(possibleFiniteState);
            var actualFiniteStateList = new ActualFiniteStateList(Guid.NewGuid(), this.cache, this.uri);
            actualFiniteStateList.PossibleFiniteStateList.Add(possibleFiniteStateList);
            actualFiniteStateList.ActualState.Add(actualFiniteState);
            this.iteration.ActualFiniteStateList.Add(actualFiniteStateList);

            var bookSuggestion = book.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy);
            this.model.ModellingAnnotation.Add(new ReviewItemDiscrepancy(Guid.NewGuid(), this.cache, this.uri) { ShortName = bookSuggestion });

            Assert.Multiple(() =>
            {
                Assert.That(bookSuggestion, Is.EqualTo("BK1-RID-001"));
                Assert.That(book.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy), Is.EqualTo("BK1-RID-002"));
                Assert.That(actualFiniteStateList.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy), Is.EqualTo("MODE-RID-001"));
                Assert.That(actualFiniteState.SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy), Is.EqualTo("ON-RID-001"));
                Assert.That(this.model.ModellingAnnotation.Single().SuggestAnnotationShortName(ClassKind.ActionItem), Is.EqualTo("BK1-RID-001-AI-001"));

                // the short-name of a state cannot be derived without its list
                Assert.That(new ActualFiniteState(Guid.NewGuid(), this.cache, this.uri).SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy), Is.EqualTo("RID-001"));
                Assert.That(new Parameter(Guid.NewGuid(), this.cache, this.uri).SuggestAnnotationShortName(ClassKind.ReviewItemDiscrepancy), Is.EqualTo("RID-001"));
            });
        }

        [Test]
        public void VerifyDescribeIndicatorAndDescribeSummary()
        {
            var closed = new ReviewItemDiscrepancy { ShortName = "RID1", Status = AnnotationStatusKind.CLOSED };
            var open = new RequestForWaiver { ShortName = "RFW2", Status = AnnotationStatusKind.OPEN };
            var note = new EngineeringModelDataNote();

            Assert.Multiple(() =>
            {
                Assert.That(Array.Empty<GenericAnnotation>().DescribeIndicator(), Is.Empty);
                Assert.That(new[] { closed }.DescribeIndicator(), Is.EqualTo("RID1"));
                Assert.That(new[] { note }.DescribeIndicator(), Is.EqualTo("NOTE"));
                Assert.That(new GenericAnnotation[] { closed, note }.DescribeIndicator(), Is.EqualTo("RID1 +1"));
                Assert.That(new GenericAnnotation[] { closed, note, open }.DescribeIndicator(), Is.EqualTo("RFW2 +2"), "an open annotation leads");
                Assert.That(() => ((IEnumerable<GenericAnnotation>)null).DescribeIndicator(), Throws.TypeOf<ArgumentNullException>());

                Assert.That(Array.Empty<GenericAnnotation>().DescribeSummary(), Is.Empty);
                Assert.That(new GenericAnnotation[] { closed, note }.DescribeSummary(), Is.EqualTo($"Review Item Discrepancy: RID1 (CLOSED){Environment.NewLine}Model Note: NOTE"));
                Assert.That(() => ((IEnumerable<GenericAnnotation>)null).DescribeSummary(), Throws.TypeOf<ArgumentNullException>());
            });
        }

        private T AddAnnotation<T>(T annotation, Thing primaryAnnotatedThing, Thing relatedThing) where T : EngineeringModelDataAnnotation
        {
            if (primaryAnnotatedThing != null)
            {
                annotation.PrimaryAnnotatedThing = new ModellingThingReference(primaryAnnotatedThing);
            }

            if (relatedThing != null)
            {
                annotation.RelatedThing.Add(new ModellingThingReference(relatedThing));
            }

            if (annotation is EngineeringModelDataNote note)
            {
                this.model.GenericNote.Add(note);
            }
            else
            {
                this.model.ModellingAnnotation.Add((ModellingAnnotationItem)(EngineeringModelDataAnnotation)annotation);
            }

            return annotation;
        }
    }
}
