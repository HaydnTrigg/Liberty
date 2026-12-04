#pragma once

#ifndef LANCER_NN_NN_MESSAGING_H
#define LANCER_NN_NN_MESSAGING_H

/*
 * nn/NN_Messaging.h
 *
 * The neural net's voice lines ("NNVoice"): a queue of lines said one after
 * the other. A line already queued is not queued again; a full queue drops
 * the new line with a warning.
 */

// The neural net's voice looked up (the neural net's set-up).
void Messaging_Init();

// Every frame: the next line when the first is done (the frame's time is not
// used).
void Messaging_Update(float delta);

// A line queued (its id; not said while a letterbox is on); streamed:
// played as a streamed sound (SoundParams::streamed).
void Messaging_Say(unsigned int line, bool streamed);
// A line queued by its name.
void Messaging_SayByName(const char* line);

#endif // LANCER_NN_NN_MESSAGING_H
