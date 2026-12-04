// Copyright (C) Ipion Software GmbH 1999-2000. All rights reserved.

#ifndef WIN32
#	pragma implementation "ivp_hull_manager_macros.hxx"
#	pragma implementation "ivp_listener_hull.hxx"
#	pragma implementation "ivp_hull_manager.hxx"
#endif

#include <ivp_physics.hxx>

#include <ivu_min_hash.hxx>
#include <ivp_hull_manager.hxx>
#include "ivp_hull_manager_macros.hxx"

// IVP_EXPORT_PRIVATE

#ifdef _DEBUG
#include <mutex>
#include <unordered_map>
#include <windows.h>

namespace
{
    std::mutex hull_debug_mutex;
    std::unordered_map<const IVP_Listener_Hull *, const IVP_Hull_Manager *> &hull_debug_listeners()
    {
	static std::unordered_map<const IVP_Listener_Hull *, const IVP_Hull_Manager *> &listeners =
	    *new std::unordered_map<const IVP_Listener_Hull *, const IVP_Hull_Manager *>;
	return listeners;
    }
}

void ivp_hull_debug_add(IVP_Hull_Manager *hm, IVP_Listener_Hull *syn){
    std::lock_guard<std::mutex> lock(hull_debug_mutex);
    hull_debug_listeners()[syn] = hm;
}

void ivp_hull_debug_remove(IVP_Listener_Hull *syn){
    std::lock_guard<std::mutex> lock(hull_debug_mutex);
    hull_debug_listeners().erase(syn);
}

void ivp_hull_debug_check_freed(const IVP_Listener_Hull *syn, const char *what){
    const IVP_Hull_Manager *hm = nullptr;
    {
	std::lock_guard<std::mutex> lock(hull_debug_mutex);
	auto it = hull_debug_listeners().find(syn);
	if (it != hull_debug_listeners().end()){
	    hm = it->second;
	}
    }
    if (hm){
	char text[256];
	_snprintf(text, sizeof(text), "IVP: %s %p is freed while hull manager %p still lists it\n", what, (const void *)syn, (const void *)hm);
	OutputDebugStringA(text);
	ivp_message("%s", text);
	__debugbreak();
    }
}
#endif

IVP_Hull_Manager_Base::IVP_Hull_Manager_Base(): sorted_synapses(8){
    gradient = center_gradient = 0.0f;
    hull_value_last_vpsi = 0.0f;
    hull_center_value_last_vpsi = 0.0f;
    hull_value_next_psi = 0.0f;
    time_of_next_reset = 0;
}

IVP_Hull_Manager_Base::~IVP_Hull_Manager_Base(){
    IVP_ASSERT( ! sorted_synapses.has_elements() );
}

void IVP_Hull_Manager::delete_hull_manager(){
    while ( sorted_synapses.has_elements() ){
	IVP_Listener_Hull *syn = (IVP_Listener_Hull *)sorted_synapses.find_min_elem();
	syn->hull_manager_is_going_to_be_deleted_event((IVP_Hull_Manager *)this);
    }
}

void   IVP_Listener_Hull::hull_manager_is_reset(IVP_FLOAT /*dt*/, IVP_FLOAT /*center_dt*/){
    ;
}

void IVP_Hull_Manager::reset_times(){
    IVP_FLOAT mt = - hull_value_last_vpsi;
    IVP_FLOAT mc = - hull_center_value_last_vpsi;
    IVP_U_Min_List_Enumerator mle(&sorted_synapses);

    while ( IVP_U_Min_List_Element *el = mle.get_next_element_header()){
	IVP_Listener_Hull *lh = (IVP_Listener_Hull *)el->element;
	el->value += mt;
	lh->hull_manager_is_reset(mt,mc);

    }
    sorted_synapses.min_value += mt;
    hull_value_last_vpsi = 0.0f;
    hull_center_value_last_vpsi = 0.0f;
    hull_value_next_psi += mt;
}

void IVP_Hull_Manager::reset_time(IVP_Time offset){
    last_vpsi_time -= offset;
}
