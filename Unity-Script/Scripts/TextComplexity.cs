using UnityEngine;

public class TextComplexity : MonoBehaviour
{
    private static string[] conjunctions = { 
        "that", "which", "who", "whom", "whose", "because", "since", "although", "though", "unless", "until", "whereas",
        "while", "after", "before", "if", "once", "provided", "when", "whenever", "where", "wherever", "as", "even though", "even if" };
    
    private const int MAX_SENTENCE_LENGTH = 97; // Maximum length of a sentence to consider for complexity
    private const int MAX_SUBORDINATE_CLAUSES = 10; // Maximum number of subordinate clauses to consider for complexity
    private const int MAX_PARSE_TREE_DEPTH = 23; // Maximum depth of the parse tree to consider for complexity

    // Calculate the complexity of a sentence based on its length, subordinate clauses, and parse tree depth
    public static float CalculateComplexity(string sentence)
    {
        int sentenceLength = CalculateSentenceLength(sentence);
        int subordinateClauses = CalculateSubordinateClauses(sentence);
        int parseTreeDepth = CalculateParseTreeDepth(sentence);

        if (sentenceLength == 0)
            return 0;

        // Normalize the complexity score based on the maximum values
        return sentenceLength / (float)MAX_SENTENCE_LENGTH / 3f +
               subordinateClauses / (float)MAX_SUBORDINATE_CLAUSES / 3f +
               parseTreeDepth / (float)MAX_PARSE_TREE_DEPTH / 3f;
    }

    // Count the number of words in a sentence
    private static int CalculateSentenceLength(string sentence)
    {
        // Calculate the length of the sentence based on the number of words
        return sentence.Split(' ').Length;
    }

    // Count the number of subordinate clauses in a sentence
    private static int CalculateSubordinateClauses(string sentence)
    {
        int count = 0;
        foreach (var conj in conjunctions)
        {
            int idx = 0;
            while ((idx = sentence.IndexOf(conj, idx, System.StringComparison.OrdinalIgnoreCase)) != -1)
            {
                count++;
                idx += conj.Length;
            }
        }
        return count;
    }

    // Approximate the depth of the parse tree for a sentence based on conjunctions and punctuation
    private static int CalculateParseTreeDepth(string sentence)
    {
        // Count commas and semicolons as proxies for embedded structure
        int commaCount = sentence.Split(',').Length - 1;
        int semicolonCount = sentence.Split(';').Length - 1;
        int conjunctionCount = 0;
        foreach (var conj in conjunctions)
        {
            int idx = 0;
            while ((idx = sentence.IndexOf(conj, idx, System.StringComparison.OrdinalIgnoreCase)) != -1)
            {
                conjunctionCount++;
                idx += conj.Length;
            }
        }
        return commaCount + semicolonCount + conjunctionCount + 1; // +1 for the main clause
    }
}
