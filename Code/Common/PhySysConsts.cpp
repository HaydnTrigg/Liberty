#include "PhySys.h"

/*
 * PhySysConsts.cpp
 *
 * The tuning values of the physics system, with their defaults. The
 * [PhySys] block of constants.ini overwrites them (Constants.cpp).
 */

float PhySys::BULLET_LENGTH_FUDGE = 0.0f;

float PhySys::PHYSICAL_SIM_RATE = 16.0f;
int PhySys::MAX_SPAWNED_MINDIST_COUNT = 100;
float PhySys::ANOM_LIMITS_MAX_VELOCITY = 1000.0f;
float PhySys::ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI = 0.94247788f;
double PhySys::MATERIAL_FRICTION = 0.1;
double PhySys::MATERIAL_ELASTICITY = 0.9;
double PhySys::MIN_TIME_BETWEEN_COLLISIONS = 0.5;
float PhySys::RMGR_LOOK_AHEAD_TIME_WORLD = 1.0f;
float PhySys::RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD = 5.0f;
float PhySys::RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD = 100.0f;
float PhySys::RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD = 1000.0f;
float PhySys::RMGR_LOOK_AHEAD_TIME_INTRA = 0.5f;
float PhySys::RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA = 0.9f;
float PhySys::RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA = 5.0f;
float PhySys::RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA = 50.0f;
float PhySys::DEFAULT_LINEAR_DAMPING = 1.0f;
float PhySys::GOLEM_CHILD_MASS = 100000.0f;
float PhySys::GOLEM_CHILD_LINEAR_DAMP = 1.0f;
float PhySys::GOLEM_MAX_DELTA_POSITION = 10.0f;
float PhySys::GOLEM_DELTA_ORIENTATION = 1.5707964f;
float PhySys::GOLEM_MAX_TORQUE = 1e12f;
float PhySys::GOLEM_FORCE_FACTOR = 0.8f;
float PhySys::GOLEM_DAMP_FACTOR = 1.0f;
float PhySys::GOLEM_TORQUE_FACTOR = 0.8f;
float PhySys::GOLEM_ANGULAR_DAMP_FACTOR = 1.0f;
float PhySys::RC_MAX_DELTA_POSITION = 50.0f;
float PhySys::RC_MAX_DELTA_ORIENTATION = 5.0f;

// The range manager looks ahead at least 2.1 steps of the default rate.
float PhySys::RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD = 2.1f / PhySys::PHYSICAL_SIM_RATE;
float PhySys::RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA = 2.1f / PhySys::PHYSICAL_SIM_RATE;

Vector PhySys::DEFAULT_ANGULAR_DAMPING(2.0f, 2.0f, 2.0f);
Vector PhySys::GOLEM_CHILD_ANGULAR_DAMP(1.0f, 1.0f, 1.0f);
Vector PhySys::GOLEM_MAX_TRANSLATION_FORCE(1e12f, 1e12f, 1e12f);
