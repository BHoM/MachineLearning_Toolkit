/*
 * This file is part of the Buildings and Habitats object Model (BHoM)
 * Copyright (c) 2015 - 2026, the respective contributors. All rights reserved.
 *
 * Each contributor holds copyright over their respective contributions.
 * The project versioning (Git) records all such contribution source information.
 *
 *
 * The BHoM is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Lesser General Public License as published by
 * the Free Software Foundation, either version 3.0 of the License, or
 * (at your option) any later version.
 *
 * The BHoM is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
 * GNU Lesser General Public License for more details.
 *
 * You should have received a copy of the GNU Lesser General Public License
 * along with this code. If not, see <https://www.gnu.org/licenses/lgpl-3.0.html>.
 */

using BH.oM.Base.Attributes;
using System;
using System.ComponentModel;

namespace BH.Engine.MachineLearning
{
    public static partial class Query
    {
        /***************************************************/
        /**** Internal Methods                          ****/
        /***************************************************/

        [Description("Whether a feature varies too little to keep: its standard deviation is at most 1e-12 times the larger of one and the size of its mean.\n" +
                     "For features of size one or more the test is relative to the mean, so it means the same in any units. For smaller features it is an absolute floor, " +
                     "so that rounding noise around zero, such as the out-of-plane coordinate of flat geometry, is dropped rather than standardised into a feature that counts as much as any other. " +
                     "The cost is that a feature whose real values are all far below one, with a spread under 1e-12, is dropped too; such a feature should be rescaled into larger units first.")]
        [Input("centre", "The feature's mean.")]
        [Input("spread", "The feature's population standard deviation.")]
        [Output("isConstant", "True if the feature should be dropped as constant.")]
        internal static bool IsConstantFeature(double centre, double spread)
        {
            return spread <= ConstantFeatureTolerance * Math.Max(1.0, Math.Abs(centre));
        }

        /***************************************************/
        /**** Private Fields                            ****/
        /***************************************************/

        // The largest spread, relative to max(1, |mean|), that still counts as no variation.
        private const double ConstantFeatureTolerance = 1e-12;

        /***************************************************/
    }
}
