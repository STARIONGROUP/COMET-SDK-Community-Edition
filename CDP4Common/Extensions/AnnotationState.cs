// -------------------------------------------------------------------------------------------------------------------------------
// <copyright file="AnnotationState.cs" company="Starion Group S.A.">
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
    /// <summary>
    /// The overall state of the annotations that are raised against a <see cref="CDP4Common.CommonData.Thing"/>
    /// </summary>
    public enum AnnotationState
    {
        /// <summary>
        /// No annotation is raised
        /// </summary>
        None,

        /// <summary>
        /// At least one annotation is open
        /// </summary>
        Open,

        /// <summary>
        /// There are annotations, and none of them is open
        /// </summary>
        Resolved
    }
}
