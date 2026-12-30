// -------------------------------------------------------------------------------------------------------------------------------
// <copyright file="AnnotationExtensions.cs" company="Starion Group S.A.">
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

namespace CDP4Common.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using CDP4Common.CommonData;
    using CDP4Common.EngineeringModelData;
    using CDP4Common.ReportingData;

    /// <summary>
    /// Extension methods to query and describe the annotations that are raised against a <see cref="Thing"/>
    /// </summary>
    public static class AnnotationExtensions
    {
        /// <summary>
        /// The human readable name and the acronym of each concrete <see cref="EngineeringModelDataAnnotation"/> class
        /// </summary>
        private static readonly Dictionary<ClassKind, (string Name, string Acronym)> AnnotationKinds = new Dictionary<ClassKind, (string Name, string Acronym)>
        {
            { ClassKind.ReviewItemDiscrepancy, ("Review Item Discrepancy", "RID") },
            { ClassKind.RequestForDeviation, ("Request for Deviation", "RFD") },
            { ClassKind.RequestForWaiver, ("Request for Waiver", "RFW") },
            { ClassKind.ChangeRequest, ("Change Request", "CR") },
            { ClassKind.ChangeProposal, ("Change Proposal", "CP") },
            { ClassKind.ContractChangeNotice, ("Contract Change Notice", "CCN") },
            { ClassKind.ActionItem, ("Action Item", "AI") },
            { ClassKind.EngineeringModelDataNote, ("Model Note", "NOTE") }
        };

        /// <summary>
        /// Queries the annotations of any kind that refer to a <see cref="Thing"/>, either as primary annotated thing or as related thing
        /// </summary>
        /// <param name="thing">The annotated <see cref="Thing"/>, which may be a clone</param>
        /// <returns>
        /// The annotations ordered by short-name; empty when <paramref name="thing"/> is null or is not part of an <see cref="EngineeringModel"/>
        /// </returns>
        /// <remarks>
        /// An annotation does not state the <see cref="Iteration"/> of the thing it refers to, so it is matched on the Iid, which a thing keeps in the
        /// next iteration. Annotations from earlier iterations are therefore included. For a frozen iteration and the things in it, the annotations
        /// that are created after the freeze are left out.
        /// The <see cref="GenericAnnotation.CreatedOn"/> of an annotation is compared with the <see cref="CDP4Common.SiteDirectoryData.IterationSetup.FrozenOn"/>
        /// of the iteration, so both must be in UTC.
        /// Every call goes through all annotations in the model. Use the overload that takes multiple things to query more than a few.
        /// </remarks>
        public static IReadOnlyList<EngineeringModelDataAnnotation> QueryAnnotations(this Thing thing)
        {
            var frozenOn = QueryFrozenOn(thing);

            return OrderByShortName(QueryAllAnnotations(QueryEngineeringModel(thing))
                .Where(annotation => IsCreatedBeforeFreeze(annotation, frozenOn) && QueryAnnotatedIids(annotation).Contains(thing.Iid)));
        }

        /// <summary>
        /// Queries the annotations of any kind that refer to each of the provided things, in one pass through the annotations of a model
        /// </summary>
        /// <param name="things">The annotated things, null items are ignored</param>
        /// <returns>
        /// The annotations of each distinct <see cref="Thing"/> instance, as returned by <see cref="QueryAnnotations(Thing)"/>; a thing without annotations has an empty list
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="things"/> is null</exception>
        public static IReadOnlyDictionary<Thing, IReadOnlyList<EngineeringModelDataAnnotation>> QueryAnnotations(this IEnumerable<Thing> things)
        {
            if (things == null)
            {
                throw new ArgumentNullException(nameof(things));
            }

            var result = new Dictionary<Thing, IReadOnlyList<EngineeringModelDataAnnotation>>();

            foreach (var thingsInModel in things.Where(thing => thing != null).Distinct().GroupBy(QueryEngineeringModel))
            {
                var annotationsByIid = QueryAllAnnotations(thingsInModel.Key)
                    .SelectMany(QueryAnnotatedIids, (annotation, iid) => (Annotation: annotation, Iid: iid))
                    .ToLookup(reference => reference.Iid, reference => reference.Annotation);

                foreach (var thing in thingsInModel)
                {
                    var frozenOn = QueryFrozenOn(thing);

                    result.Add(thing, OrderByShortName(annotationsByIid[thing.Iid].Where(annotation => IsCreatedBeforeFreeze(annotation, frozenOn))));
                }
            }

            return result;
        }

        /// <summary>
        /// Queries the review requests that refer to a <see cref="Thing"/>, see <see cref="IsReviewRequest"/>
        /// </summary>
        /// <param name="thing">The annotated <see cref="Thing"/>, which may be a clone</param>
        /// <returns>
        /// The review requests ordered by short-name; empty when <paramref name="thing"/> is null or is not part of an <see cref="EngineeringModel"/>
        /// </returns>
        public static IReadOnlyList<ModellingAnnotationItem> QueryReviewRequests(this Thing thing)
        {
            return thing.QueryAnnotations().OfType<ModellingAnnotationItem>().Where(IsReviewRequest).ToList();
        }

        /// <summary>
        /// Asserts whether an annotation is a <see cref="ReviewItemDiscrepancy"/>, a <see cref="RequestForDeviation"/> or a <see cref="RequestForWaiver"/>
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <returns>True for one of these three kinds, false otherwise</returns>
        public static bool IsReviewRequest(this GenericAnnotation annotation)
        {
            return annotation is ReviewItemDiscrepancy || annotation is RequestForDeviation || annotation is RequestForWaiver;
        }

        /// <summary>
        /// Asserts whether an annotation still needs action
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <returns>
        /// True when the status is <see cref="AnnotationStatusKind.OPEN"/>; an annotation that has no status, such as a note, is never open
        /// </returns>
        public static bool IsOpen(this GenericAnnotation annotation)
        {
            return annotation is ModellingAnnotationItem { Status: AnnotationStatusKind.OPEN };
        }

        /// <summary>
        /// Queries the overall state of a set of annotations
        /// </summary>
        /// <param name="annotations">The annotations</param>
        /// <returns>The <see cref="AnnotationState"/></returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotations"/> is null</exception>
        public static AnnotationState QueryState(this IEnumerable<GenericAnnotation> annotations)
        {
            var allAnnotations = annotations.ToList();

            if (allAnnotations.Count == 0)
            {
                return AnnotationState.None;
            }

            return allAnnotations.Any(IsOpen) ? AnnotationState.Open : AnnotationState.Resolved;
        }

        /// <summary>
        /// Queries the human readable name of a kind of annotation, such as "Review Item Discrepancy"
        /// </summary>
        /// <param name="classKind">The <see cref="ClassKind"/> of a concrete <see cref="EngineeringModelDataAnnotation"/></param>
        /// <returns>The name</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="classKind"/> is not such an annotation</exception>
        public static string QueryAnnotationName(this ClassKind classKind)
        {
            return QueryAnnotationKind(classKind).Name;
        }

        /// <summary>
        /// Queries the acronym of a kind of annotation, such as "RID"
        /// </summary>
        /// <param name="classKind">The <see cref="ClassKind"/> of a concrete <see cref="EngineeringModelDataAnnotation"/></param>
        /// <returns>The acronym</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="classKind"/> is not such an annotation</exception>
        public static string QueryAnnotationAcronym(this ClassKind classKind)
        {
            return QueryAnnotationKind(classKind).Acronym;
        }

        /// <summary>
        /// Suggests a short-name for a new annotation
        /// </summary>
        /// <param name="thing">The <see cref="Thing"/> to annotate</param>
        /// <param name="classKind">The <see cref="ClassKind"/> of the new annotation</param>
        /// <returns>
        /// The first short-name of the form THING-KIND-nnn that is free in the model, such as "REQ1-RID-001"; the first part is left out for a thing without a short-name
        /// </returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="classKind"/> is not a concrete <see cref="EngineeringModelDataAnnotation"/></exception>
        public static string SuggestAnnotationShortName(this Thing thing, ClassKind classKind)
        {
            var acronym = classKind.QueryAnnotationAcronym();
            var thingShortName = QueryThingShortName(thing);
            var prefix = string.IsNullOrWhiteSpace(thingShortName) ? acronym : $"{thingShortName}-{acronym}";

            var usedShortNames = new HashSet<string>(QueryAllAnnotations(QueryEngineeringModel(thing))
                .OfType<ModellingAnnotationItem>()
                .Select(annotation => annotation.ShortName));

            var sequenceNumber = 1;

            while (usedShortNames.Contains($"{prefix}-{sequenceNumber:D3}"))
            {
                sequenceNumber++;
            }

            return $"{prefix}-{sequenceNumber:D3}";
        }

        /// <summary>
        /// Describes the kind of an annotation, such as "Review Item Discrepancy"
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <returns>The name of the kind, or the <see cref="ClassKind"/> when it is not an <see cref="EngineeringModelDataAnnotation"/></returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotation"/> is null</exception>
        public static string DescribeKind(this GenericAnnotation annotation)
        {
            if (annotation == null)
            {
                throw new ArgumentNullException(nameof(annotation));
            }

            return AnnotationKinds.TryGetValue(annotation.ClassKind, out var annotationKind) ? annotationKind.Name : annotation.ClassKind.ToString();
        }

        /// <summary>
        /// Describes an annotation by its short-name
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <returns>
        /// The short-name; the acronym of the kind when there is none, or the <see cref="ClassKind"/> when it is not an <see cref="EngineeringModelDataAnnotation"/>
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotation"/> is null</exception>
        public static string DescribeShortName(this GenericAnnotation annotation)
        {
            if (annotation == null)
            {
                throw new ArgumentNullException(nameof(annotation));
            }

            if (annotation is ModellingAnnotationItem modellingAnnotationItem && !string.IsNullOrWhiteSpace(modellingAnnotationItem.ShortName))
            {
                return modellingAnnotationItem.ShortName;
            }

            return AnnotationKinds.TryGetValue(annotation.ClassKind, out var annotationKind) ? annotationKind.Acronym : annotation.ClassKind.ToString();
        }

        /// <summary>
        /// Describes the status of an annotation
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <returns>The status, or an empty string for an annotation that has none, such as a note</returns>
        public static string DescribeStatus(this GenericAnnotation annotation)
        {
            return (annotation as ModellingAnnotationItem)?.Status.ToString() ?? string.Empty;
        }

        /// <summary>
        /// Describes a set of annotations as a short badge: the short-name of the first open annotation, or else of the first one, and
        /// the number of other annotations
        /// </summary>
        /// <param name="annotations">The annotations</param>
        /// <returns>The badge, such as "REQ1-RID-001 +2", or an empty string when there are no annotations</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotations"/> is null</exception>
        public static string DescribeIndicator(this IEnumerable<GenericAnnotation> annotations)
        {
            var allAnnotations = annotations.ToList();

            if (allAnnotations.Count == 0)
            {
                return string.Empty;
            }

            var shortName = (allAnnotations.FirstOrDefault(IsOpen) ?? allAnnotations[0]).DescribeShortName();

            return allAnnotations.Count == 1 ? shortName : $"{shortName} +{allAnnotations.Count - 1}";
        }

        /// <summary>
        /// Describes a set of annotations, with one line per annotation that has its kind, its short-name and its status if it has one
        /// </summary>
        /// <param name="annotations">The annotations</param>
        /// <returns>The lines, or an empty string when there are no annotations</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotations"/> is null</exception>
        public static string DescribeSummary(this IEnumerable<GenericAnnotation> annotations)
        {
            return string.Join(Environment.NewLine, annotations.Select(DescribeAnnotation));
        }

        /// <summary>
        /// Describes a single annotation as a line of the summary
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <returns>The kind, the short-name and the status if there is one</returns>
        private static string DescribeAnnotation(GenericAnnotation annotation)
        {
            var status = annotation.DescribeStatus();
            var description = $"{annotation.DescribeKind()}: {annotation.DescribeShortName()}";

            return status.Length == 0 ? description : $"{description} ({status})";
        }

        /// <summary>
        /// Queries the name and the acronym of a kind of annotation
        /// </summary>
        /// <param name="classKind">The <see cref="ClassKind"/> of the annotation</param>
        /// <returns>The name and the acronym</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="classKind"/> is not a concrete <see cref="EngineeringModelDataAnnotation"/></exception>
        private static (string Name, string Acronym) QueryAnnotationKind(ClassKind classKind)
        {
            return AnnotationKinds.TryGetValue(classKind, out var annotationKind)
                ? annotationKind
                : throw new ArgumentException($"{classKind} is not a concrete EngineeringModelDataAnnotation", nameof(classKind));
        }

        /// <summary>
        /// Queries the short-name of a <see cref="Thing"/>
        /// </summary>
        /// <param name="thing">The <see cref="Thing"/></param>
        /// <returns>The short-name, or null when there is none</returns>
        private static string QueryThingShortName(Thing thing)
        {
            return thing is ActualFiniteState { Container: null } ? null : (thing as IShortNamedThing)?.ShortName;
        }

        /// <summary>
        /// Queries the <see cref="EngineeringModel"/> that a <see cref="Thing"/> is, or is contained by
        /// </summary>
        /// <param name="thing">The <see cref="Thing"/></param>
        /// <returns>The <see cref="EngineeringModel"/>, or null when there is none</returns>
        private static EngineeringModel QueryEngineeringModel(Thing thing)
        {
            return thing as EngineeringModel ?? thing?.GetContainerOfType<EngineeringModel>();
        }

        /// <summary>
        /// Queries all annotations in an <see cref="EngineeringModel"/>, of which the notes are contained separately
        /// </summary>
        /// <param name="engineeringModel">The <see cref="EngineeringModel"/>, may be null</param>
        /// <returns>The annotations; empty when <paramref name="engineeringModel"/> is null</returns>
        private static IEnumerable<EngineeringModelDataAnnotation> QueryAllAnnotations(EngineeringModel engineeringModel)
        {
            return engineeringModel == null
                ? Enumerable.Empty<EngineeringModelDataAnnotation>()
                : engineeringModel.ModellingAnnotation.Concat<EngineeringModelDataAnnotation>(engineeringModel.GenericNote);
        }

        /// <summary>
        /// Queries the unique identifiers of the things that an annotation refers to
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <returns>The distinct unique identifiers, without those of references that could not be resolved</returns>
        private static IEnumerable<Guid> QueryAnnotatedIids(EngineeringModelDataAnnotation annotation)
        {
            return annotation.RelatedThing
                .Append(annotation.PrimaryAnnotatedThing)
                .Select(reference => reference?.ReferencedThing?.Iid ?? Guid.Empty)
                .Where(iid => iid != Guid.Empty)
                .Distinct();
        }

        /// <summary>
        /// Queries the moment at which the <see cref="Iteration"/> that a <see cref="Thing"/> is, or is contained by, was frozen
        /// </summary>
        /// <param name="thing">The <see cref="Thing"/></param>
        /// <returns>The moment, or null when the <see cref="Iteration"/> is not frozen, its setup is not resolved or there is no <see cref="Iteration"/></returns>
        private static DateTime? QueryFrozenOn(Thing thing)
        {
            return (thing as Iteration ?? thing?.GetContainerOfType<Iteration>())?.IterationSetup?.FrozenOn;
        }

        /// <summary>
        /// Asserts whether an annotation already existed when an <see cref="Iteration"/> was frozen
        /// </summary>
        /// <param name="annotation">The annotation</param>
        /// <param name="frozenOn">The moment at which the <see cref="Iteration"/> was frozen, or null when it is not frozen</param>
        /// <returns>True when it did, or when the <see cref="Iteration"/> is not frozen; false otherwise</returns>
        private static bool IsCreatedBeforeFreeze(EngineeringModelDataAnnotation annotation, DateTime? frozenOn)
        {
            return frozenOn == null || annotation.CreatedOn <= frozenOn;
        }

        /// <summary>
        /// Orders annotations by the short-name that is shown for them
        /// </summary>
        /// <param name="annotations">The annotations</param>
        /// <returns>The ordered annotations</returns>
        private static IReadOnlyList<EngineeringModelDataAnnotation> OrderByShortName(IEnumerable<EngineeringModelDataAnnotation> annotations)
        {
            return annotations.OrderBy(DescribeShortName, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
