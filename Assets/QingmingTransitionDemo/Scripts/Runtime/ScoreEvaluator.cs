using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Deterministic C# scoring engine implementing PROJECT_CONTEXT.md v1.1 Section 4 verbatim.
    /// The LLM never assigns final grades or seal ranks.
    /// </summary>
    public static class ScoreEvaluator
    {
        public static bool IsDuplicateOrTooSimilar(string previousText, string currentText, float similarityThreshold = 0.80f)
        {
            string a = NormalizeForSimilarity(previousText);
            string b = NormalizeForSimilarity(currentText);
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            {
                return false;
            }
            if (string.Equals(a, b, StringComparison.Ordinal))
            {
                return true;
            }

            int minLen = Mathf.Min(a.Length, b.Length);
            int maxLen = Mathf.Max(a.Length, b.Length);
            if (minLen >= 4 && (a.Contains(b) || b.Contains(a)) && (float)minLen / maxLen >= 0.78f)
            {
                return true;
            }

            int dist = ComputeLevenshteinDistance(a, b);
            float similarity = 1f - (float)dist / maxLen;
            return similarity >= similarityThreshold;
        }

        public static CaseOutcomeSummary EvaluateSingleCase(CaseSessionRecord record)
        {
            var summary = new CaseOutcomeSummary
            {
                caseId = record != null ? record.caseId : string.Empty,
                caseTitle = record != null ? record.caseTitle : string.Empty,
                isResolved = record != null && record.isResolved,
                roundsUsed = record != null ? record.roundsUsed : 0,
                etiquetteScore = 0,
                strategyScore = 0,
                efficiencyScore = 0
            };

            if (record == null)
            {
                return summary;
            }

            int validCount = 0;
            int sumEtiquette = 0;
            int sumStrategy = 0;

            if (record.turns != null)
            {
                for (int i = 0; i < record.turns.Count; i++)
                {
                    DialogueTurnRecord turn = record.turns[i];
                    if (turn == null || turn.isDuplicate || turn.response == null)
                    {
                        continue;
                    }
                    int etq = Mathf.Clamp(turn.response.score_etiquette, 0, 3);
                    int emp = Mathf.Clamp(turn.response.score_empathy, 0, 3);
                    int act = Mathf.Clamp(turn.response.score_actionability, 0, 3);
                    sumEtiquette += etq;
                    sumStrategy += (emp + act);
                    validCount++;
                }
            }

            if (validCount > 0)
            {
                float avgEtiquette = sumEtiquette / (float)validCount;
                float avgStrategy = sumStrategy / (float)validCount;
                summary.etiquetteScore = Mathf.RoundToInt(Mathf.Clamp01(avgEtiquette / 3f) * 10f);
                summary.strategyScore = Mathf.RoundToInt(Mathf.Clamp01(avgStrategy / 6f) * 10f);
            }

            if (record.isResolved)
            {
                if (record.roundsUsed <= 3) summary.efficiencyScore = 10;
                else if (record.roundsUsed == 4) summary.efficiencyScore = 8;
                else if (record.roundsUsed == 5) summary.efficiencyScore = 6;
                else summary.efficiencyScore = 4;
            }
            else
            {
                summary.efficiencyScore = 0;
            }

            return summary;
        }

        public static ColophonEvaluationResult Evaluate(
            IReadOnlyList<CaseSessionRecord> experiencedCases,
            ExhibitionMode mode)
        {
            var result = new ColophonEvaluationResult
            {
                isSingleCaseMode = mode == ExhibitionMode.SingleCaseQuickPlay,
                caseOutcomes = new List<CaseOutcomeSummary>(),
                selectedPlayerQuotes = ExtractPlayerQuotes(experiencedCases, 2)
            };

            if (experiencedCases == null || experiencedCases.Count == 0)
            {
                result.rankLabel = "待察";
                result.anyCaseResolved = false;
                return result;
            }

            int sumEtq = 0;
            int sumStr = 0;
            int sumEff = 0;
            int count = 0;
            bool anyResolved = false;

            for (int i = 0; i < experiencedCases.Count; i++)
            {
                CaseSessionRecord rec = experiencedCases[i];
                if (rec == null)
                {
                    continue;
                }
                CaseOutcomeSummary single = EvaluateSingleCase(rec);
                result.caseOutcomes.Add(single);
                sumEtq += single.etiquetteScore;
                sumStr += single.strategyScore;
                sumEff += single.efficiencyScore;
                if (single.isResolved)
                {
                    anyResolved = true;
                }
                count++;
            }

            if (count == 0)
            {
                result.rankLabel = "待察";
                result.anyCaseResolved = false;
                return result;
            }

            result.etiquetteScore = Mathf.RoundToInt(sumEtq / (float)count);
            result.strategyScore = Mathf.RoundToInt(sumStr / (float)count);
            result.efficiencyScore = Mathf.RoundToInt(sumEff / (float)count);
            result.totalScore = result.etiquetteScore + result.strategyScore + result.efficiencyScore;
            result.anyCaseResolved = anyResolved;

            if (!anyResolved)
            {
                // Single-case unresolved OR multi-case zero resolved -> forced "待察"
                result.rankLabel = "待察";
            }
            else if (result.totalScore >= 24)
            {
                result.rankLabel = "神品";
            }
            else if (result.totalScore >= 16)
            {
                result.rankLabel = "妙品";
            }
            else if (result.totalScore >= 10)
            {
                result.rankLabel = "逸品";
            }
            else
            {
                result.rankLabel = "待察";
            }

            return result;
        }

        public static List<string> ExtractPlayerQuotes(IReadOnlyList<CaseSessionRecord> experiencedCases, int maxQuotes = 2)
        {
            var candidates = new List<QuoteCandidate>();
            if (experiencedCases != null)
            {
                for (int i = 0; i < experiencedCases.Count; i++)
                {
                    CaseSessionRecord rec = experiencedCases[i];
                    if (rec == null || rec.turns == null)
                    {
                        continue;
                    }
                    for (int j = 0; j < rec.turns.Count; j++)
                    {
                        DialogueTurnRecord turn = rec.turns[j];
                        if (turn == null || turn.isDuplicate || turn.response == null)
                        {
                            continue;
                        }
                        string text = (turn.playerText ?? string.Empty).Trim();
                        if (text.Length < 4)
                        {
                            continue;
                        }
                        int score = Mathf.Clamp(turn.response.score_etiquette, 0, 3)
                            + Mathf.Clamp(turn.response.score_empathy, 0, 3)
                            + Mathf.Clamp(turn.response.score_actionability, 0, 3);
                        bool goodLen = text.Length >= 6 && text.Length <= 42;
                        candidates.Add(new QuoteCandidate
                        {
                            text = text.Length > 42 ? text.Substring(0, 42) + "…" : text,
                            score = score,
                            lenPenalty = goodLen ? 0 : 1,
                            distFromIdeal = Mathf.Abs(text.Length - 18)
                        });
                    }
                }
            }

            candidates.Sort((x, y) =>
            {
                int byScore = y.score.CompareTo(x.score);
                if (byScore != 0) return byScore;
                int byLenBand = x.lenPenalty.CompareTo(y.lenPenalty);
                if (byLenBand != 0) return byLenBand;
                return x.distFromIdeal.CompareTo(y.distFromIdeal);
            });

            var selected = new List<string>();
            for (int i = 0; i < candidates.Count && selected.Count < maxQuotes; i++)
            {
                bool tooSimilar = false;
                for (int k = 0; k < selected.Count; k++)
                {
                    if (IsDuplicateOrTooSimilar(selected[k], candidates[i].text, 0.72f))
                    {
                        tooSimilar = true;
                        break;
                    }
                }
                if (!tooSimilar)
                {
                    selected.Add(candidates[i].text);
                }
            }
            return selected;
        }

        private struct QuoteCandidate
        {
            public string text;
            public int score;
            public int lenPenalty;
            public int distFromIdeal;
        }

        private static string NormalizeForSimilarity(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (char.IsWhiteSpace(ch) || char.IsPunctuation(ch) || char.IsSymbol(ch))
                {
                    continue;
                }
                sb.Append(char.ToLowerInvariant(ch));
            }
            return sb.ToString();
        }

        private static int ComputeLevenshteinDistance(string a, string b)
        {
            int n = a.Length;
            int m = b.Length;
            if (n == 0) return m;
            if (m == 0) return n;

            int[] prev = new int[m + 1];
            int[] curr = new int[m + 1];
            for (int j = 0; j <= m; j++)
            {
                prev[j] = j;
            }

            for (int i = 1; i <= n; i++)
            {
                curr[0] = i;
                for (int j = 1; j <= m; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int del = prev[j] + 1;
                    int ins = curr[j - 1] + 1;
                    int sub = prev[j - 1] + cost;
                    curr[j] = Mathf.Min(Mathf.Min(del, ins), sub);
                }
                int[] swap = prev;
                prev = curr;
                curr = swap;
            }
            return prev[m];
        }
    }
}
