"""Project structural beam ends onto the readable parent span label."""

from dataclasses import dataclass
from math import atan2, degrees, isfinite

from src.utils.geometry import Point3D, distance


PARENT_LABEL_REVISION = "parent_label_v1"


@dataclass(frozen=True)
class ParentLabelDirection:
    parent_span_id: str
    angle_deg: float | None = None
    swaps_ends: bool | None = None


def parent_label_direction(
    parent_span_id: str, points: tuple[Point3D, ...]
) -> ParentLabelDirection:
    """Use the directed segment at the midpoint of the full physical path."""
    segments = [(a, b, distance(a, b)) for a, b in zip(points, points[1:])]
    length = sum(segment[2] for segment in segments)
    if not isfinite(length) or length <= 0.0:
        return ParentLabelDirection(parent_span_id)
    remaining = length / 2.0
    for start, end, segment_length in segments:
        if segment_length <= 0.0:
            continue
        if remaining > segment_length:
            remaining -= segment_length
            continue
        dx, dy = end[0] - start[0], end[1] - start[1]
        if dx == dy == 0.0:
            break
        angle = degrees(atan2(dy, dx))
        if angle > 90.0:
            return ParentLabelDirection(parent_span_id, angle - 180.0, True)
        if angle <= -90.0:
            return ParentLabelDirection(parent_span_id, angle + 180.0, True)
        return ParentLabelDirection(parent_span_id, angle, False)
    return ParentLabelDirection(parent_span_id)
