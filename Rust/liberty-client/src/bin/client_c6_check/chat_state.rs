use crate::f;
use crate::scenario::Scenario;
use crate::scenario::list_text;
use crate::state::number;
use liberty_client::Modal;
use liberty_client::PerformanceOptions;
use liberty_client::interface::ControlNotification;
use liberty_client::interface::IWindowSetup;
use liberty_client::interface::KeyMapState;
use liberty_client::interface::KeyMapStateBase;
use liberty_client::interface::RichTextEditWindow;
use liberty_client::interface::WindowCast;
use liberty_client::interface::WindowControl;
use liberty_client::interface::WindowManager;
use liberty_client::screens::Chat;
use liberty_client::screens::ChatTextInputDisplay;
use liberty_client::screens::GeneralDialogs;
use liberty_client::screens::Messaging;
use liberty_client::screens::NeuroNet;
use liberty_client::screens::NeuroNetArrivalText;
use liberty_client::screens::NeuroNetExit;
use liberty_client::screens::NeuroNetHelp;
use liberty_client::screens::NeuroNetPause;
use liberty_client::screens::NeuroNetPreferences;
use liberty_client::screens::PreferenceResolution;
use liberty_client::screens::PreferencesSetup;
use liberty_client::screens::PromptKind;
use liberty_client::screens::Rollover;
use liberty_client::screens::ToolTip;
use liberty_client::screens::ToolTipInfo;
use liberty_game::common::BaseId;
use liberty_game::common::BinaryRdlWriter;
use liberty_game::common::ClientId;
use liberty_game::common::ObjectId;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlWriter;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::TextNode;
use liberty_game::common::TextStyle;
use liberty_game::server::ChatId;
use liberty_game::server::GroupMessage;
use liberty_game::server::GroupMessageType;
use liberty_platform::VirtualKey;
use std::cell::RefCell;
use std::rc::Rc;

fn text_list(text: &str) -> Rc<dyn RenderDisplayList> {
    let list: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
    let node: Rc<dyn RdlNode> = TextNode::new_new_text_length(text, -1);
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
    list
}

fn chat_id(text: &str) -> ChatId {
    match text {
        "system" => ChatId::system(),
        "local" => ChatId::local(),
        "group" => ChatId::group(),
        "universe" => ChatId::universe(),
        "console" => ChatId::console(),
        "control" => ChatId::group_control(),
        client => ChatId::new_client(ClientId::new(number(client))),
    }
}

fn input() -> Rc<ChatTextInputDisplay> {
    let window = WindowManager::find(Some("CTID")).expect("the chat input is not open");
    ChatTextInputDisplay::cast_window(&window).expect("not the chat input")
}

fn key_state(arguments: &[&str]) -> Rc<dyn KeyMapState> {
    let state = KeyMapStateBase::new_rc();
    state.down.set(true);
    state.from_keyboard.set(true);
    match arguments[0] {
        "key" => state.key.set(VirtualKey(number(arguments[1]))),
        _ => state.character.set(number(arguments[1])),
    }
    state
}

fn tip(arguments: &[&str]) -> Rc<ToolTipInfo> {
    let tip = ToolTipInfo::new();
    tip.id.set(number(arguments[0]));
    tip.text_id.set(StringId(number(arguments[0])));
    tip
}

const ASK_IDS: StringId = StringId(1860);

fn ask(scenario: &Scenario, arguments: &[&str]) {
    let result = Rc::new(RefCell::new(String::new()));
    let (kind, answer) = (arguments[0].to_string(), result.clone());
    Modal::run(async move {
        let text = match kind.as_str() {
            "yesno" => GeneralDialogs::ask_yes_no(ASK_IDS).await.to_string(),
            "text" => {
                let mut text = "given".to_string();
                let accepted = GeneralDialogs::ask_text(ASK_IDS, &mut text).await;
                format!("{accepted} [{text}]")
            }
            "choice" => {
                let mut choice = -1;
                let accepted = GeneralDialogs::ask_choice(
                    &text_list("question"),
                    &text_list("one"),
                    &text_list("two"),
                    &mut choice,
                )
                .await;
                format!("{accepted} {choice}")
            }
            _ => {
                GeneralDialogs::show_error(ASK_IDS, false).await;
                "closed".to_string()
            }
        };
        *answer.borrow_mut() = text;
    });
    let mut frames = 0;
    while Modal::advance() {
        frames += 1;
        if frames == 3 {
            let window = WindowManager::find(Some(if arguments[0] == "error" {
                "NN_Error"
            } else {
                "NN_Prompt"
            }))
            .expect("nothing is asked");
            let control = scenario.control(&window, arguments[1]);
            window.as_control().expect("not a control").handle_message(
                ControlNotification::Clicked,
                Some(&control),
                0,
            );
        }
        assert!(frames < 100, "the wait does not end");
    }
    scenario.line(&format!("answer {}", result.borrow()));
}

pub fn run(scenario: &Scenario, command: &str, arguments: &[&str]) -> bool {
    let rest = |skip: usize| arguments[skip..].join(" ");
    let client = || ClientId::new(number(arguments[0]));
    match command {
        "member" => Chat::add_member(Some(&rest(2)), client(), arguments[1] == "1"),
        "member-remove" => Chat::remove_member(client(), arguments[1] == "1"),
        "member-rank" => Chat::set_member_rank(client(), number(arguments[1])),
        "member-group" => Chat::set_member_group_id(client(), number(arguments[1])),
        "member-system" => {
            Chat::set_member_system(client(), SystemId::from_nickname(Some(arguments[1])))
        }
        "chat-send" => Chat::send_text(&rest(1), chat_id(arguments[0])),
        "chat-receive" => {
            let mut buffer = vec![0u8; 1024];
            let mut written = 0;
            assert!(BinaryRdlWriter::new().write_buffer(
                &text_list(&rest(1)),
                &mut buffer,
                1024,
                &mut written
            ));
            Chat::receive(chat_id(arguments[0]), &buffer[..written as usize], written);
        }
        "chat-garbage" => Chat::receive(ChatId::system(), &[1, 2, 3, 4, 5, 6, 7], 7),
        "group-message" => {
            let message = GroupMessage {
                r#type: GroupMessageType(number(arguments[0])),
                client: ClientId::new(number(arguments[1])),
            };
            Chat::receive(
                ChatId::group_control(),
                &message.to_bytes(),
                GroupMessage::SIZE as u32,
            );
        }
        "trade-request" => Chat::add_trade_request(ObjectId {
            value: number(arguments[0]),
        }),
        "trade-request-remove" => Chat::remove_trade_request(ObjectId {
            value: number(arguments[0]),
        }),
        "chat-window" => {
            Chat::create_message_window();
            Chat::show_message_window(arguments[0] == "1");
        }
        "chat-layout" => Chat::set_message_window_layout(arguments[0] == "1"),
        "chat-reset" => Chat::reset(),
        "chat-shutdown" => Chat::shutdown(),
        "chat-target" => Chat::set_chat_target(chat_id(arguments[0])),
        "motd" => Chat::set_message_of_the_day(&rest(0)),
        "chat-dump" => {
            scenario.line(&format!(
                "target {} motd {}{}",
                Chat::chat_target().value(),
                Chat::message_of_the_day_version(),
                list_text(&Chat::message_of_the_day())
            ));
            if let Some(log) = Chat::chat_log() {
                scenario.line(&format!(
                    "whole {}{}",
                    log.whole_log.change_count.get(),
                    list_text(&log.whole_log.list)
                ));
                scenario.line(&format!(
                    "recent {}{}",
                    log.recent_lines.change_count.get(),
                    list_text(&log.recent_lines.list)
                ));
            }
            if let Some(members) = Chat::group_members() {
                for (id, member) in members.entries() {
                    scenario.line(&format!(
                        "member {} {} {} {:08x}{}",
                        id.value(),
                        member.group_id.get(),
                        member.rank.get(),
                        member.system.get().value,
                        list_text(&member.name)
                    ));
                }
            }
        }
        "input" => Chat::set_input_open(arguments[0] == "1"),
        "input-key" => scenario.line(&format!(
            "handled {}",
            input().handle_key(&key_state(&["key", arguments[0]]))
        )),
        "input-type" => {
            for unit in rest(0).encode_utf16() {
                input().handle_character(&key_state(&["character", &unit.to_string()]));
            }
        }
        "input-dump" => {
            let input = input();
            scenario.line(&format!(
                "input target {} length {}",
                input.target.get().value(),
                input.get_length()
            ));
            scenario.line(&format!(
                "prefix{}",
                list_text(&input.rich_text_edit_window_base().prefix)
            ));
            scenario.line(&format!(
                "style{}",
                list_text(&input.rich_text_edit_window_base().style)
            ));
        }
        "preferences" => {
            let setup: Rc<dyn IWindowSetup> = PreferencesSetup::new(arguments[0] == "game");
            WindowManager::create_window(
                Some("NN_Preferences".to_string()),
                Some("NN_Preferences".to_string()),
                None,
                Some(&setup),
            );
        }
        "options-apply" => {
            NeuroNetPreferences::apply_defaults();
            PerformanceOptions::apply_all();
        }
        "modes" => {
            let window = NeuroNetPreferences::cast_window(&scenario.window("NN_Preferences"))
                .expect("not the preferences");
            let sizes = [
                (800, 600),
                (1024, 768),
                (1152, 864),
                (1280, 960),
                (1600, 1200),
            ];
            let offered = arguments[0]
                .bytes()
                .enumerate()
                .filter(|&(_, mode)| mode == b'1');
            *window.resolutions.borrow_mut() = offered
                .map(|(index, _)| PreferenceResolution {
                    width: sizes[index % sizes.len()].0,
                    height: sizes[index % sizes.len()].1,
                    bits_per_pixel: if index < sizes.len() { 16 } else { 32 },
                })
                .collect();
            window.layout_rows(StringId::Invalid);
        }
        "options" => {
            for name in arguments {
                let callback = PerformanceOptions::require_callback(name);
                let base = callback.performance_options_callback_class_base();
                scenario.line(&format!(
                    "option {name} {} {}",
                    f(base.value.get()),
                    f(base.applied.get())
                ));
            }
        }
        "error" => GeneralDialogs::open_error(StringId(number(arguments[0])), None),
        "network-operation" => {
            GeneralDialogs::open_network_operation(StringId(number(arguments[0])))
        }
        "network-operation-close" => GeneralDialogs::close_network_operation(),
        "blocking" => GeneralDialogs::open_blocking(),
        "blocking-close" => GeneralDialogs::close_blocking(),
        "prompt" => {
            let kind = [PromptKind::TextEntry, PromptKind::YesNo, PromptKind::Choice]
                [number::<usize>(arguments[0])];
            let prompt = GeneralDialogs::open_prompt(kind).expect("no prompt");
            prompt.set_text(StringId(number(arguments[1])), TextStyle::DialogSmall);
            prompt.set_choice(0, &text_list("first choice"));
            prompt.set_choice(1, &text_list("second choice"));
            prompt.capture_mouse();
        }
        "ask" => ask(scenario, arguments),
        "pause" => NeuroNetPause::open(),
        "exit" => NeuroNetExit::open(),
        "arrival" => match arguments[0] {
            "base" => NeuroNetArrivalText::show_base_arrival(number(arguments[1])),
            "system" => NeuroNetArrivalText::show_system(),
            "delayed" => NeuroNetArrivalText::show_system_delayed(),
            "string" => NeuroNetArrivalText::show_string(
                number(arguments[1]),
                StringId(number(arguments[2])),
            ),
            "location" => {
                NeuroNetArrivalText::show_arrival_location(StringId(number(arguments[1])))
            }
            _ => NeuroNetArrivalText::finish(),
        },
        "rollover" => Rollover::show_ids(StringId(number(arguments[0])), number(arguments[1])),
        "rollover-at" => Rollover::show_at(
            StringId(number(arguments[0])),
            number(arguments[1]),
            number(arguments[2]),
        ),
        "rollover-request" => Rollover::request_tip(&tip(arguments)),
        "tip-request" => ToolTip::request_tip(&tip(arguments)),
        "tip-tick" => {
            ToolTip::update_f64(number(arguments[0]));
            Rollover::update_f64(number(arguments[0]));
        }
        "tip-dump" => {
            if let Some(window) = ToolTip::with_window(|window| window.borrow().clone()) {
                let base = &window.base;
                scenario.line(&format!(
                    "tooltip [{}] {} {} {} {}",
                    base.text.text.value.borrow().as_deref().unwrap_or("null"),
                    base.base.visible.get(),
                    window.shown_tip.id.get(),
                    f(window.hover_time.get()),
                    window.dismissed.get()
                ));
            }
            if let Some(window) = Rollover::with_window(|window| window.borrow().clone()) {
                let base = &window.base;
                scenario.line(&format!(
                    "rollover [{}] {} {} {} {} {}",
                    base.text.text.value.borrow().as_deref().unwrap_or("null"),
                    base.base.visible.get(),
                    window.shown_tip.id.get(),
                    f(window.show_time_left.get()),
                    f(window.hover_time.get()),
                    window.rollover_table.borrow().len()
                ));
            }
        }
        "say" => {
            Messaging::say_by_name(Some(arguments[0]));
            scenario.line(&format!("queued {}", Messaging::messages().len()));
        }
        "base-trade" => {
            let list: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
            let all = arguments[1];
            NeuroNetHelp::append_base_trade(
                &list,
                BaseId::from_nickname(Some(arguments[0])),
                all.contains('g'),
                all.contains('e'),
                all.contains('s'),
            );
            scenario.line(&format!("trade{}", list_text(&list)));
        }
        "colors" => {
            for step in -10..=10 {
                let value = step as f32 / 10.0;
                let (gauge, color) = (
                    NeuroNet::get_gauge_color(value.abs()),
                    NeuroNet::get_reputation_color(value),
                );
                scenario.line(&format!(
                    "color {step} {}.{}.{}.{} {}.{}.{}.{} {}",
                    gauge.r,
                    gauge.g,
                    gauge.b,
                    gauge.a,
                    color.r,
                    color.g,
                    color.b,
                    color.a,
                    NeuroNet::get_reputation_level(value) as i32
                ));
            }
        }
        _ => return false,
    }
    true
}
