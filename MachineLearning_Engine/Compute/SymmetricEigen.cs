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
using System.Linq;

namespace BH.Engine.MachineLearning
{
    public static partial class Compute
    {
        /***************************************************/
        /**** Internal Methods                          ****/
        /***************************************************/

        [Description("Eigenvalues and eigenvectors of a real symmetric matrix by cyclic Jacobi rotation, sorted by descending eigenvalue.\n" +
                     "Exact and fully deterministic, which matters in a UI that re-solves constantly, and accurate for the small eigenvalues a variance threshold has to judge. " +
                     "Each eigenvector's sign is fixed so its first largest entry is positive, entries within a hair of the largest counting as equal. " +
                     "This keeps the sign steady when entries are equal in size, as in the (1, -1) direction of two standardised features; " +
                     "two entries that differ by about that hair can still swap which one sets the sign.")]
        [Input("matrix", "A square symmetric matrix of finite numbers, at any scale. It is not modified.")]
        [Output("eigen", "Values holds the eigenvalues, largest first. Vectors holds the eigenvectors as its columns: Vectors[row, i] is entry row of the eigenvector for Values[i].")]
        internal static (double[] Values, double[,] Vectors) SymmetricEigen(double[,] matrix)
        {
            if (matrix == null)
                throw new ArgumentNullException(nameof(matrix));

            int d = matrix.GetLength(0);
            if (matrix.GetLength(1) != d)
                throw new ArgumentException("The matrix must be square.", nameof(matrix));

            double largestEntry = 0.0;
            for (int i = 0; i < d; i++)
            {
                for (int j = 0; j < d; j++)
                {
                    double value = matrix[i, j];
                    if (double.IsNaN(value) || double.IsInfinity(value))
                        throw new ArgumentException($"The matrix must hold finite numbers, but entry [{i}, {j}] is {value}.", nameof(matrix));

                    largestEntry = Math.Max(largestEntry, Math.Abs(value));
                }
            }

            for (int i = 0; i < d; i++)
                for (int j = i + 1; j < d; j++)
                    if (Math.Abs(matrix[i, j] - matrix[j, i]) > SymmetryTolerance * largestEntry)
                        throw new ArgumentException($"The matrix must be symmetric, but entries [{i}, {j}] and [{j}, {i}] differ.", nameof(matrix));

            // Work on a copy scaled so its largest entry is about one: a is driven towards diagonal while v accumulates the rotations.
            // The scale is a power of two, so dividing by it is exact and the rotations are the same as on the matrix itself,
            // but the sums of squares below can no longer overflow or underflow, and the tolerances hold at any scale.
            double scale = PowerOfTwoAtLeast(largestEntry);
            double[,] a = new double[d, d];
            for (int i = 0; i < d; i++)
            {
                for (int j = i; j < d; j++)
                {
                    // The upper triangle is used and mirrored, so the copy is exactly symmetric.
                    a[i, j] = matrix[i, j] / scale;
                    a[j, i] = a[i, j];
                }
            }

            double[,] v = new double[d, d];
            for (int i = 0; i < d; i++)
                v[i, i] = 1.0;

            // Rotations leave the sum of squares of every entry unchanged, so both tolerances are set once.
            // Converged once the off-diagonal entries carry a rounding error's share of the matrix. An entry smaller than
            // the skip level is left alone; the skip level sits a factor d below, so skipped entries alone can never block convergence.
            double frobeniusSquared = 0.0;
            for (int i = 0; i < d; i++)
                for (int j = 0; j < d; j++)
                    frobeniusSquared += a[i, j] * a[i, j];

            double converged = MachineEpsilon * MachineEpsilon * frobeniusSquared;
            double negligible = d == 0 ? 0.0 : MachineEpsilon * Math.Sqrt(frobeniusSquared) / d;

            // Jacobi converges quadratically on a symmetric matrix and a small one settles in a few sweeps; the cap is only a safeguard.
            bool isConverged = false;
            for (int sweep = 0; sweep <= MaximumSweeps; sweep++)
            {
                double off = 0.0;
                for (int p = 0; p < d - 1; p++)
                    for (int q = p + 1; q < d; q++)
                        off += a[p, q] * a[p, q];

                if (off <= converged)
                {
                    isConverged = true;
                    break;
                }

                // The last pass only measures what the final sweep left.
                if (sweep == MaximumSweeps)
                    break;

                for (int p = 0; p < d - 1; p++)
                {
                    for (int q = p + 1; q < d; q++)
                    {
                        if (Math.Abs(a[p, q]) <= negligible)
                            continue;

                        // The rotation that zeroes a[p, q]. Taking the smaller root keeps the angle
                        // under 45 degrees, which stops rounding error building up across sweeps.
                        double theta = (a[q, q] - a[p, p]) / (2.0 * a[p, q]);
                        double t = theta == 0.0 ? 1.0 : Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
                        double c = 1.0 / Math.Sqrt(t * t + 1.0);
                        double s = t * c;

                        JacobiRotate(a, v, d, p, q, c, s);
                    }
                }
            }

            if (!isConverged)
                Engine.Base.Compute.RecordWarning($"The eigenvalues did not fully settle within {MaximumSweeps} sweeps, so they may be slightly inaccurate.");

            double[] values = new double[d];
            for (int i = 0; i < d; i++)
                values[i] = a[i, i] * scale;

            return SortEigenDescending(values, v, d);
        }

        /***************************************************/
        /**** Private Fields                            ****/
        /***************************************************/

        // The gap between 1 and the next double. Not double.Epsilon, which is the smallest positive double.
        private const double MachineEpsilon = 2.220446049250313e-16;

        // Mirrored entries may differ by this share of the largest entry, enough for both triangles computed with different rounding.
        private const double SymmetryTolerance = 1e-10;

        // Eigenvector entries within this share of the largest magnitude count as equally large when fixing the sign.
        private const double SignTieTolerance = 1e-9;

        // The most Jacobi sweeps before giving up; a converging matrix needs far fewer.
        private const int MaximumSweeps = 50;

        /***************************************************/
        /**** Private Methods                           ****/
        /***************************************************/

        // The smallest power of two at least the given magnitude, kept within the range of a double; one for a zero matrix.
        private static double PowerOfTwoAtLeast(double magnitude)
        {
            if (magnitude == 0.0)
                return 1.0;

            double scale = 1.0;
            while (scale < magnitude && scale <= double.MaxValue / 2.0)
                scale *= 2.0;
            while (scale / 2.0 >= magnitude && scale / 2.0 > 0.0)
                scale /= 2.0;

            return scale;
        }

        /***************************************************/

        private static void JacobiRotate(double[,] a, double[,] v, int d, int p, int q, double c, double s)
        {
            double app = a[p, p];
            double aqq = a[q, q];
            double apq = a[p, q];

            a[p, p] = c * c * app - 2.0 * s * c * apq + s * s * aqq;
            a[q, q] = s * s * app + 2.0 * s * c * apq + c * c * aqq;
            a[p, q] = 0.0;
            a[q, p] = 0.0;

            for (int i = 0; i < d; i++)
            {
                if (i != p && i != q)
                {
                    double aip = a[i, p];
                    double aiq = a[i, q];
                    a[i, p] = c * aip - s * aiq;
                    a[p, i] = a[i, p];
                    a[i, q] = s * aip + c * aiq;
                    a[q, i] = a[i, q];
                }

                double vip = v[i, p];
                double viq = v[i, q];
                v[i, p] = c * vip - s * viq;
                v[i, q] = s * vip + c * viq;
            }
        }

        /***************************************************/

        // Sorts by descending eigenvalue and makes each eigenvector's first largest-magnitude entry positive.
        // An eigenvector and its negation are equally valid, so without this rule the sign is whatever the arithmetic produced.
        // Entries that tie in magnitude are common, as in the (1, -1) direction of two standardised features, and rounding
        // decides which of them is larger by a hair; treating near-equal entries as tied and taking the first stops that flipping the sign.
        // Any rule that picks a sign must switch somewhere: this one moves the switch from exact ties, which are common, to entries
        // that differ by about the tolerance, which are not.
        private static (double[] Values, double[,] Vectors) SortEigenDescending(double[] values, double[,] vectors, int d)
        {
            int[] order = Enumerable.Range(0, d).OrderByDescending(i => values[i]).ToArray();

            double[] sortedValues = new double[d];
            double[,] sortedVectors = new double[d, d];

            for (int i = 0; i < d; i++)
            {
                int from = order[i];
                sortedValues[i] = values[from];

                double maximum = 0.0;
                for (int r = 0; r < d; r++)
                    maximum = Math.Max(maximum, Math.Abs(vectors[r, from]));

                int largest = 0;
                while (Math.Abs(vectors[largest, from]) < maximum * (1.0 - SignTieTolerance))
                    largest++;

                double sign = vectors[largest, from] < 0.0 ? -1.0 : 1.0;

                for (int r = 0; r < d; r++)
                    sortedVectors[r, i] = sign * vectors[r, from];
            }

            return (sortedValues, sortedVectors);
        }

        /***************************************************/
    }
}
