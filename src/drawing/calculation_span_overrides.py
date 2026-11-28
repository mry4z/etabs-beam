"""Model-specific, reviewed span groupings for calculation drawing exports."""

from dataclasses import replace
from typing import Mapping

from src.core.beam_line_span_analyzer import BeamLineSpanResult, BeamSpan
from src.core.geometry_extractor import BeamGeometry
from src.core.numbering import canonical_span_id
from src.utils.geometry import distance


def calculation_topology(
    topology: BeamLineSpanResult,
    beams: Mapping[str, BeamGeometry],
    merges: Mapping[str, list[str]],
    expected_sources: Mapping[str, list[str]],
    tolerance_mm: float,
) -> BeamLineSpanResult:
    """Merge approved consecutive, same-section spans for calculation only."""
    def span_id(span: BeamSpan) -> str:
        return canonical_span_id(span.story, span.beam_type, span.line_number, span.span_index)

    by_id = {span_id(span): span for span in topology.spans}
    for key, names in expected_sources.items():
        if key not in by_id or tuple(names) != by_id[key].source_objects:
            raise ValueError(f"Calculation override source mismatch: {key}")
    replacements = {}
    consumed = set()
    for output_id, members in merges.items():
        if (len(members) < 2 or output_id not in members
                or len(set(members)) != len(members) or consumed.intersection(members)
                or any(key not in expected_sources for key in members)):
            raise ValueError(f"Invalid calculation span merge: {output_id}")
        spans = [by_id[key] for key in members]
        for left, right in zip(spans, spans[1:]):
            if (left.beam_line_id != right.beam_line_id or right.span_index != left.span_index + 1
                    or distance(left.j_point, right.i_point) > tolerance_mm):
                raise ValueError(f"Calculation span merge requires consecutive connected spans: {members}")
        sources = tuple(dict.fromkeys(name for span in spans for name in span.source_objects))
        if len({beams[name].section for name in sources}) != 1:
            raise ValueError(f"Calculation span merge requires a common section: {members}")
        path = spans[0].path_points + tuple(point for span in spans[1:] for point in span.path_points[1:])
        replacements[output_id] = replace(by_id[output_id], source_objects=sources, path_points=path)
        consumed.update(members)
    return replace(topology, spans=tuple(
        replacements.get(key, span)
        for span in topology.spans
        if (key := span_id(span)) not in consumed or key in replacements
    ))
