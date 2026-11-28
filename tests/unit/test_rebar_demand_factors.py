import math

import pytest

from src.cli import _fresh_demand_factors, _parser
from src.design.detailing import (
    BeamRegionDemand,
    make_fresh_detailing_engine,
    normalize_rebar_demand_factors,
)
from src.design.offline_style import DRAWING_V3_POLICY_ID
from src.design.v3 import V3_COVERAGE_SOLVER_REVISION_ID
from src.rebar_workbook import (
    PAYLOAD_SCHEMA_VERSION,
    _engine_demand,
    _payload_rebar_demand_factors,
    _record_effective_control_audit,
    redetail_payload,
)


def test_cli_fresh_factor_defaults_and_overrides():
    assert _fresh_demand_factors(_parser().parse_args([])) == {
        "top_rebar_factor": 1.05,
        "bottom_rebar_factor": 1.15,
        "stirrup_factor": 1.10,
    }
    args = _parser().parse_args(["--top-rebar-factor", "1.2"])
    assert _fresh_demand_factors(args) == {
        "top_rebar_factor": 1.2,
        "bottom_rebar_factor": 1.15,
        "stirrup_factor": 1.10,
    }


@pytest.mark.parametrize("value", [0.99, math.inf, math.nan, True])
def test_rebar_demand_factors_reject_values_below_one_or_nonfinite(value):
    with pytest.raises(ValueError, match="finite and >= 1"):
        normalize_rebar_demand_factors(top_rebar_factor=value)


def test_engine_demand_scales_longitudinal_values_and_preserves_al_and_controls():
    control = {
        "top_total_station_mm": 100.0,
        "top_total_mm2": 100.0,
        "top_demand_mm2": 120.0,
        "bottom_total_mm2": 200.0,
        "av_over_s": 0.4,
        "at_over_s": 0.2,
        "al_mm2": 80.0,
        "top_total_combo": "TOP",
        "top_demand_combo": "TOP",
        "bottom_total_combo": "BOTTOM",
        "av_combo": "SHEAR",
        "al_combo": "TORSION",
        "top_flex_mm2": 60.0,
        "bottom_flex_mm2": 180.0,
    }
    factors = {
        "top_rebar_factor": 1.05,
        "bottom_rebar_factor": 1.15,
        "stirrup_factor": 1.10,
    }
    demand = _engine_demand("left", control, factors)

    assert demand.as_top_total_mm2 == pytest.approx(126.0)
    assert demand.as_bottom_total_mm2 == pytest.approx(230.0)
    assert demand.al_torsion_mm2 == 80.0
    assert demand.as_flex_top_mm2 == pytest.approx(63.0)
    assert demand.as_flex_bottom_mm2 == pytest.approx(207.0)
    assert control["top_demand_mm2"] == 120.0
    assert control["bottom_total_mm2"] == 200.0


def test_stirrup_combo_uses_scaled_source_or_unscaled_shear_and_minimum():
    source_governs = BeamRegionDemand(
        "middle", 0, 0, 0, 1.0, 0.1, 0, stirrup_factor=1.10,
    )
    shear_governs = BeamRegionDemand(
        "left", 0, 0, 0, 0.4, 0.2, 0,
        capacity_shear_av_over_s_mm2_per_mm=0.8,
        stirrup_factor=1.10,
    )

    assert source_governs.scaled_source_combo_demand_mm2_per_mm == pytest.approx(1.32)
    assert source_governs.required_combined_av_over_s_mm2_per_mm(0.3) == pytest.approx(1.32)
    assert source_governs.at_over_s_mm2_per_mm == 0.1
    assert source_governs.transverse_required_av_over_s_mm2_per_mm == 1.0
    assert shear_governs.required_combined_av_over_s_mm2_per_mm(0.5) == pytest.approx(1.2)


def test_raw_controls_and_scaled_source_combo_are_both_recorded():
    controls = {
        "left": {
            "top_demand_mm2": 100.0,
            "bottom_total_mm2": 200.0,
            "av_over_s": 0.4,
            "at_over_s": 0.2,
        }
    }
    raw = {
        "left_top_demand_mm2": 100.0,
        "left_bottom_total_mm2": 200.0,
        "left_av_over_s": 0.4,
        "left_at_over_s": 0.2,
    }
    factors = {
        "top_rebar_factor": 1.05,
        "bottom_rebar_factor": 1.15,
        "stirrup_factor": 1.10,
    }

    _record_effective_control_audit(raw, controls, factors)

    assert raw["left_top_demand_mm2"] == 100.0
    assert raw["left_bottom_total_mm2"] == 200.0
    assert raw["left_effective_top_demand_mm2"] == pytest.approx(105.0)
    assert raw["left_effective_bottom_demand_mm2"] == pytest.approx(230.0)
    assert raw["left_scaled_source_combo_demand_mm2_per_mm"] == pytest.approx(0.88)


def test_legacy_replay_payload_missing_factors_uses_neutral_factors():
    assert _payload_rebar_demand_factors({}) == {
        "top_rebar_factor": 1.0,
        "bottom_rebar_factor": 1.0,
        "stirrup_factor": 1.0,
    }


@pytest.mark.parametrize("coverage_enabled", [False, True])
def test_v3_implicit_replay_restores_recorded_coverage_parameters(coverage_enabled):
    engine = make_fresh_detailing_engine(DRAWING_V3_POLICY_ID, candidate_lookup="off")
    solver_revision = (
        V3_COVERAGE_SOLVER_REVISION_ID
        if coverage_enabled
        else engine.coordination_solver_revision_id
    )
    parameters = dict(engine.detailing_policy_parameters)
    parameters["v3_coverage_schedule_enabled"] = coverage_enabled
    parameters["coordination_solver_revision_id"] = solver_revision
    payload = {
        "metadata": {
            "schema_version": PAYLOAD_SCHEMA_VERSION,
            "detailing_policy_id": DRAWING_V3_POLICY_ID,
            "detailing_policy_revision_id": engine.detailing_policy_revision_id,
            "detailing_policy_parameters": parameters,
            "detailing_policy_rules_file": str(engine.offline_style_library.path),
            "ranking_mode": engine.ranking_mode,
            "v3_coverage_schedule_enabled": coverage_enabled,
            "coordination_solver_revision_id": solver_revision,
        },
        "raw_rows": [],
        "review_rows": [],
        "final_rows": [],
    }

    replayed = redetail_payload(payload)

    assert replayed["metadata"]["detailing_policy_parameters"]["v3_coverage_schedule_enabled"] is coverage_enabled
    assert replayed["metadata"]["coordination_solver_revision_id"] == solver_revision
