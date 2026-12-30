namespace LIFT.Models;

/// <summary>Rows read from the database for one admin question, already formatted for display.</summary>
public sealed record AdminAiTable(string Title, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows,
    int Total, IReadOnlyList<string> Conditions, bool Arabic);
